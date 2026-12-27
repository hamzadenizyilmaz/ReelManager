using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Authentication;

public sealed class PasswordResetService(IDbConnectionFactory factory, IOptionsMonitor<SmtpOptions> smtp,
    IOptionsMonitor<SecurityOptions> security, ILogger<PasswordResetService> logger) : BaseService
{
    public async Task<ServiceResult> RequestAsync(string email, CancellationToken ct)
    {
        var options = smtp.CurrentValue;
        if (!options.Enabled || string.IsNullOrWhiteSpace(options.Host) || string.IsNullOrWhiteSpace(options.SenderAddress))
            return Failure("MAIL_UNAVAILABLE", "Mail delivery is not configured.", 503);

        await using var conn = await factory.OpenConnectionAsync(ct);
        var token = SecurityHelper.GenerateSecureToken(32);
        var hash = SecurityHelper.Sha256Hex(token);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var user = await conn.QuerySingleOrDefaultAsync<(long Id, string Email)>(
            $"SELECT Id, Email FROM Users WITH (UPDLOCK) WHERE Email = @address {AuthService.IdentityCollation} AND IsActive = 1",
            new { address = email.Trim() }, tx);
        const string response = "If eligible, you will receive a single-use password reset code.";
        if (user.Id == 0) return Success(response);
        await conn.ExecuteAsync(
            @"DELETE FROM PasswordResetTokens WHERE UserId = @Id;
              INSERT INTO PasswordResetTokens (UserId, TokenHash, ExpiresAt)
              VALUES (@Id, @hash, DATEADD(minute, 15, SYSUTCDATETIME()))", new { user.Id, hash }, tx);
        await tx.CommitAsync(ct);

        try
        {
            using var message = new MimeMessage();
            message.From.Add(new MailboxAddress(options.SenderName, options.SenderAddress));
            message.To.Add(MailboxAddress.Parse(user.Email));
            message.Subject = "ReelManager password reset";
            message.Body = new TextPart("plain") { Text = $"Your single-use code expires in 15 minutes.\n{token}\nIgnore this message if you did not request a reset." };
            using var client = new SmtpClient { Timeout = 15000 };
            await client.ConnectAsync(options.Host, options.Port,
                options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
            if (!string.IsNullOrWhiteSpace(options.Username))
                await client.AuthenticateAsync(options.Username, options.Password, ct);
            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Keep the public response uniform even if a specific mailbox rejects mail.
            logger.LogError("MAIL_UNAVAILABLE during password recovery ({ErrorType})", ex.GetType().Name);
            await conn.ExecuteAsync("DELETE FROM PasswordResetTokens WHERE TokenHash = @hash", new { hash });
        }
        return Success(response);
    }

    public async Task<ServiceResult> ResetAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        if (!security.CurrentValue.PasswordPolicy.Accepts(request.NewPassword))
            return Failure("WEAK_PASSWORD", "Password does not meet policy.", 422);
        await using var conn = await factory.OpenConnectionAsync(ct);
        var hash = SecurityHelper.Sha256Hex(request.Token.Trim());
        var id = await conn.ExecuteScalarAsync<long?>(
            "SELECT UserId FROM PasswordResetTokens WHERE TokenHash = @hash AND ExpiresAt > SYSUTCDATETIME()", new { hash });
        if (!id.HasValue) return Failure("INVALID_RESET_TOKEN", "Invalid or expired reset code.", 400);
        var password = SecurityHelper.HashPassword(request.NewPassword);
        await using var tx = await conn.BeginTransactionAsync(ct);
        var changed = await conn.ExecuteAsync(
            @"UPDATE Users SET PasswordHash = @password, SecurityStamp = @stamp, MustChangePassword = 0,
                FailedLoginCount = 0, IsLockedOut = 0, LockedOutUntil = NULL, UpdatedAt = SYSUTCDATETIME()
              WHERE Id = @id AND IsActive = 1 AND EXISTS (SELECT 1 FROM PasswordResetTokens WITH (UPDLOCK, HOLDLOCK)
                WHERE UserId = @id AND TokenHash = @hash AND ExpiresAt > SYSUTCDATETIME())",
            new { id, password, hash, stamp = SecurityHelper.GenerateSecureToken(24) }, tx);
        if (changed != 1) return Failure("INVALID_RESET_TOKEN", "Invalid or expired reset code.", 400);
        await AuthService.RevokeCredentialsAsync(conn, tx, id.Value);
        await tx.CommitAsync(ct);
        return Success("Password changed. Sign in again.");
    }
}
