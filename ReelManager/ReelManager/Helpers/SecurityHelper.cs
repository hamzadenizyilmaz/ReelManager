using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace ReelManager.Helpers;

public static class SecurityHelper
{
    private const int Pbkdf2Iterations = 310_000;
    private const int SaltSize = 32;
    private const int HashSize = 32;

    public static string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA512,
            HashSize);
        return $"PBKDF2$SHA512${Pbkdf2Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// Verifies PBKDF2-SHA512 hashes and legacy ReelManager v2.x bcrypt hashes ($2a$/$2b$/$2y$).
    /// </summary>
    public static (bool IsValid, bool NeedsRehash) VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
            return (false, false);

        // Legacy bcrypt support for migrated ReelManager v2.x accounts
        if (storedHash.StartsWith("$2a$", StringComparison.Ordinal) ||
            storedHash.StartsWith("$2b$", StringComparison.Ordinal) ||
            storedHash.StartsWith("$2y$", StringComparison.Ordinal))
        {
            try
            {
                var ok = BCrypt.Net.BCrypt.Verify(password, storedHash);
                return (ok, ok);
            }
            catch
            {
                return (false, false);
            }
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 5 || parts[0] != "PBKDF2" || parts[1] != "SHA512")
            return (false, false);

        if (!int.TryParse(parts[2], out var iterations) || iterations < 100_000)
            return (false, false);

        byte[] salt;
        byte[] expected;
        try
        {
            salt = Convert.FromBase64String(parts[3]);
            expected = Convert.FromBase64String(parts[4]);
        }
        catch
        {
            return (false, false);
        }

        var actual = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            iterations,
            HashAlgorithmName.SHA512,
            expected.Length);

        var valid = CryptographicOperations.FixedTimeEquals(actual, expected);
        return (valid, valid && iterations < Pbkdf2Iterations);
    }

    public static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string Sha256Hex(byte[] data)
    {
        var bytes = SHA256.HashData(data);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GenerateSecureToken(int byteCount = 32)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteCount);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static string GenerateCode(string prefix, int randomBytes = 6)
    {
        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(randomBytes));
        return $"{prefix}-{hex}";
    }

    /// <summary>
    /// Validates an outbound URL against SSRF (blocks non-HTTP(S), loopback, link-local, RFC1918 private networks, metadata IPs).
    /// </summary>
    public static async Task<(bool IsSafe, string? Reason)> ValidateExternalUrlAsync(string url, bool allowPrivate = false, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return (false, "Invalid URL format.");

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return (false, "Only http and https schemes are allowed.");

        if (!string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrWhiteSpace(uri.Host))
            return (false, "Host is required.");

        if (allowPrivate) return (true, null);
        var hostLower = uri.Host.ToLowerInvariant();
        if (hostLower is "localhost" or "127.0.0.1" or "::1" or "0.0.0.0" ||
            hostLower.EndsWith(".local", StringComparison.Ordinal) ||
            hostLower.EndsWith(".internal", StringComparison.Ordinal))
        {
            return (false, "Local and internal hosts are blocked.");
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            if (addresses.Length == 0)
                return (false, "Host could not be resolved.");

            foreach (var ip in addresses)
            {
                if (IsPrivateOrReservedIp(ip))
                    return (false, $"Resolved IP {ip} is in a private or reserved range.");
            }
            return (true, null);
        }
        catch (SocketException)
        {
            return (false, "DNS resolution failed.");
        }
    }

    /// <summary>
    /// Checks a link that only users open, such as a datasheet. The server never fetches it, so no DNS lookup is needed
    /// and intranet or offline installations keep working.
    /// </summary>
    public static bool IsWebLink(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 && uri.Host.Length > 0 &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    public static bool IsPrivateOrReservedIp(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
            return true;

        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 10 ||
                   b[0] == 127 ||
                   b[0] == 0 ||
                   (b[0] == 169 && b[1] == 254) || // Link-local / cloud metadata 169.254.169.254
                   (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                   (b[0] == 192 && b[1] == 168) ||
                   (b[0] == 100 && b[1] >= 64 && b[1] <= 127) || // CGNAT
                   (b[0] == 192 && b[1] == 0 && b[2] is 0 or 2) || (b[0] == 198 && b[1] is 18 or 19) || // IETF, benchmarking
                   (b[0] == 198 && b[1] == 51 && b[2] == 100) || (b[0] == 203 && b[1] == 0 && b[2] == 113) ||
                   b[0] >= 224; // Multicast, reserved, broadcast
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast ||
                   (b[0] & 0xfe) == 0xfc || // ULA fc00::/7
                   // Transition prefixes embed an IPv4 address: 64:ff9b::/96, 2002::/16, 2001::/32 and ::/96.
                   (b[0] == 0 && b[1] == 0x64) || (b[0] == 0x20 && b[1] == 0x02) || (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0) ||
                   b.AsSpan(0, 12).IndexOfAnyExcept((byte)0) < 0;
        }

        return true;
    }

    /// <summary>
    /// Neutralizes spreadsheet formula injection (CSV/XLSX) for cells starting with =, +, -, @, tab, or CR.
    /// </summary>
    public static string SanitizeSpreadsheetCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var first = value.TrimStart().FirstOrDefault();
        if (first is '=' or '+' or '-' or '@' || value[0] is '\t' or '\r' or '\n')
            return "'" + value;
        return value;
    }
}
