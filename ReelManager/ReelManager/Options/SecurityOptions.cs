namespace ReelManager.Options;

public sealed class SecurityOptions
{
    public const string Section = "Security";
    public string DataProtectionKeysPath { get; set; } = "keys";
    public bool EnableHttps { get; set; }
    public bool EnableHsts { get; set; }
    public bool EnableCsrfProtection { get; set; } = true;
    public bool EnableSecurityHeaders { get; set; } = true;
    public bool EnableSecurityShield { get; set; } = true;
    public bool EnableAuditLogging { get; set; } = true;
    public int MaximumLoginAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    public PasswordPolicyOptions PasswordPolicy { get; set; } = new();
}

public sealed class PasswordPolicyOptions
{
    public const string Section = "Security:PasswordPolicy";
    public int MinimumLength { get; set; } = 10;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public bool RequireDigit { get; set; } = true;
    public bool RequireSpecialCharacter { get; set; }
}
