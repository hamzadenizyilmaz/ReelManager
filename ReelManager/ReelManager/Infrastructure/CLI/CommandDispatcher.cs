using System.Data;
using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Database;
using ReelManager.DTOs;
using ReelManager.Infrastructure.CLI.Commands;
using ReelManager.Infrastructure.CLI.Output;
using ReelManager.Services.Backup;
using ReelManager.Services.Installer;
using ReelManager.Services.Updates;

namespace ReelManager.Infrastructure.CLI;

public static class CommandDispatcher
{
    private static readonly HashSet<string> CliRoots = new(StringComparer.OrdinalIgnoreCase)
    {
        "--help", "-h", "help", "--version", "-v", "version",
        "install", "doctor", "server", "auth",
        "component", "reel", "stock", "warehouse", "location",
        "project", "bom", "production", "procurement", "supplier",
        "report", "import", "export", "database", "backup", "update", "system"
    };

    public static bool IsCliCommand(string[] args)
    {
        if (args.Length == 0) return false;
        if (string.Equals(args[0], "serve", StringComparison.OrdinalIgnoreCase)) return false;
        if (args[0].StartsWith("--urls", StringComparison.OrdinalIgnoreCase) ||
            args[0].StartsWith("--environment", StringComparison.OrdinalIgnoreCase) ||
            args[0].StartsWith("--contentRoot", StringComparison.OrdinalIgnoreCase))
            return false;

        return CliRoots.Contains(args[0]) || !args[0].StartsWith("--", StringComparison.Ordinal);
    }

    public static async Task<int> ExecuteAsync(string[] args, IServiceProvider services)
    {
        var jsonMode = args.Contains("--json", StringComparer.OrdinalIgnoreCase);
        var cmd = args[0].ToLowerInvariant();
        var sub = args.Length > 1 && !args[1].StartsWith('-') ? args[1].ToLowerInvariant() : string.Empty;

        try
        {
            return cmd switch
            {
                "--help" or "-h" or "help" => PrintHelp(),
                "--version" or "-v" or "version" => PrintVersion(jsonMode),
                "doctor" => RunDoctor(services, jsonMode),
                "install" => await RunInstallAsync(args, services, jsonMode),
                "database" => await RunDatabaseAsync(sub, args, services, jsonMode),
                "backup" => await RunBackupAsync(sub, args, services, jsonMode),
                "update" => await RunUpdateAsync(services),
                "system" when sub == "version" => PrintVersion(jsonMode),
                "system" when sub == "health" => await RunDatabaseAsync("status", args, services, jsonMode),
                "server" or "auth" or "component" or "reel" or "stock" or "warehouse" or "location" or "project" or "bom" or "production" or "procurement" or "supplier" or "report" or "import" or "export"
                    => await RemoteApiCommands.ExecuteAsync(cmd, sub, args, services),
                _ => Unknown(jsonMode)
            };
        }
        catch (Exception ex)
        {
            // The type and SQL number identify the cause. Messages may contain connection details and stay hidden.
            var detail = ex is SqlException sql ? $"SQL {sql.Number}" : ex is DomainException domain ? domain.Code : ex.GetType().Name;
            CliOutputFormatter.WriteError($"Command failed ({detail}). Check configuration and service availability.", jsonMode, ex is DomainException { Code: var code } ? code : "CLI_FAILED");
            return 1;
        }
    }

    private static int Unknown(bool jsonMode)
    {
        CliOutputFormatter.WriteError("Unsupported command. Run help for usage.", jsonMode, "CLI_UNKNOWN");
        return 2;
    }

    private static int PrintHelp()
    {
        Console.WriteLine($"""
            ReelManager {ApplicationOptions.Current} — Electronics Component, Reel & Production Management Platform (AGPL-3.0)
            Database Engine: Microsoft SQL Server (Microsoft.Data.SqlClient + Dapper)

            Usage:
              ReelManager                          Start Web/API server
              ReelManager serve                    Start Web/API server
              ReelManager --version [--json]       Show version information
              ReelManager --help                   Show this help

            Local Maintenance Commands (reads/writes single appsettings.json):
              ReelManager install [--db-host <host> --db-instance <inst> --db-port <port> --db-name <db> --db-integrated | --db-user <user> --db-password-env <variable> --db-trust-cert --email <email> --username <user> --password-stdin]
              ReelManager doctor [--json]          Check .NET runtime, appsettings.json, disk, and SQL Server readiness
              ReelManager database test|status|validate|migrate|info [--json]
              ReelManager backup create|list|verify|delete|restore [--id <backupId> --confirm RESTORE-<backupId>] [--json]
              ReelManager update check             Check GitHub Releases for updates
              ReelManager system health|version    Inspect system status

            REST API Commands (--server <url> --api-key-env <variable> | --token-env <variable>):
              ReelManager server status | component list|search | reel list | warehouse list | location list | stock movements | bom list | production list
            """);
        return 0;
    }

    private static int PrintVersion(bool jsonMode)
    {
        var info = new
        {
            product = "ReelManager",
            version = ApplicationOptions.Current,
            databaseEngine = "Microsoft SQL Server",
            license = "AGPL-3.0",
            runtime = RuntimeInformation.FrameworkDescription,
            os = RuntimeInformation.OSDescription
        };
        if (jsonMode) CliOutputFormatter.WriteJson(info);
        else Console.WriteLine($"ReelManager {info.version} [Microsoft SQL Server] ({info.runtime}, {info.os})");
        return 0;
    }

    private static int RunDoctor(IServiceProvider services, bool jsonMode)
    {
        var installer = services.GetRequiredService<InstallerService>();
        var reqs = installer.CheckRequirements();
        var status = installer.GetStatus();

        if (jsonMode)
            CliOutputFormatter.WriteJson(new { status, requirements = reqs });
        else
        {
            Console.WriteLine($"ReelManager Doctor — Installed: {status.IsInstalled} | Engine: {status.DatabaseEngine}");
            foreach (var c in reqs.Checks)
                Console.WriteLine($"  [{(c.Passed ? "PASS" : "FAIL")}] {c.Name}: {c.CurrentValue} (required: {c.RequiredValue})");
        }
        return reqs.AllPassed ? 0 : 1;
    }

    private static async Task<int> RunInstallAsync(string[] args, IServiceProvider services, bool jsonMode)
    {
        var installer = services.GetRequiredService<InstallerService>();
        if (installer.GetStatus().IsInstalled)
        {
            CliOutputFormatter.WriteError("ReelManager is already installed.", jsonMode);
            return 2;
        }

        var email = CliOutputFormatter.GetArgValue(args, "--email") ?? Prompt("Admin Email");
        var username = CliOutputFormatter.GetArgValue(args, "--username") ?? Prompt("Admin Username");
        var firstName = CliOutputFormatter.GetArgValue(args, "--first-name") ?? "System";
        var lastName = CliOutputFormatter.GetArgValue(args, "--last-name") ?? "Administrator";
        var password = args.Contains("--password-stdin", StringComparer.OrdinalIgnoreCase)
            ? (await Console.In.ReadLineAsync()) ?? string.Empty
            : PromptSecret("Admin Password (min 10 chars)");

        var integrated = args.Contains("--db-integrated", StringComparer.OrdinalIgnoreCase);
        var trustCert = args.Contains("--db-trust-cert", StringComparer.OrdinalIgnoreCase);
        var createDb = args.Contains("--create-db", StringComparer.OrdinalIgnoreCase);
        var encryptArg = CliOutputFormatter.GetArgValue(args, "--db-encrypt");
        var encrypt = !string.Equals(encryptArg, "false", StringComparison.OrdinalIgnoreCase);

        var req = new InstallExecuteRequest
        {
            AcceptedLicense = true,
            ApplicationName = CliOutputFormatter.GetArgValue(args, "--app-name") ?? "ReelManager",
            PublicUrl = CliOutputFormatter.GetArgValue(args, "--url") ?? "http://localhost:5080",
            AdminEmail = email,
            AdminUsername = username,
            AdminFirstName = firstName,
            AdminLastName = lastName,
            AdminPassword = password,
            Database = new DatabaseConfigRequest
            {
                Host = CliOutputFormatter.GetArgValue(args, "--db-host") ?? "localhost",
                InstanceName = CliOutputFormatter.GetArgValue(args, "--db-instance"),
                Port = int.TryParse(CliOutputFormatter.GetArgValue(args, "--db-port"), out var port) ? port : null,
                Database = CliOutputFormatter.GetArgValue(args, "--db-name") ?? "ReelManager",
                IntegratedSecurity = integrated,
                Username = CliOutputFormatter.GetArgValue(args, "--db-user"),
                Password = CliOutputFormatter.GetArgValue(args, "--db-password-env") is string variable
                    ? Environment.GetEnvironmentVariable(variable)
                    : CliOutputFormatter.GetArgValue(args, "--db-pass"),
                Encrypt = encrypt,
                TrustServerCertificate = trustCert,
                CreateDatabaseIfNotExists = createDb
            }
        };

        var result = await installer.ExecuteInstallAsync(req, bypassTokenCheck: true, CancellationToken.None);
        if (jsonMode) CliOutputFormatter.WriteJson(result);
        else if (result.Succeeded) Console.WriteLine($"Installation completed! Version: {result.Data!.Version}, Database: {result.Data.DatabaseName} ({result.Data.ServerEdition})");
        else CliOutputFormatter.WriteError(result.Message ?? "Installation failed.", false, result.Code ?? "CLI_FAILED");

        return result.Succeeded ? 0 : 1;
    }

    private static async Task<int> RunDatabaseAsync(string sub, string[] args, IServiceProvider services, bool jsonMode)
    {
        var schema = services.GetRequiredService<IDatabaseSchemaManager>();
        var dbFactory = services.GetRequiredService<IDbConnectionFactory>();

        if (sub == "seed-benchmark")
        {
            if (!args.Contains("--confirm-test-data", StringComparer.OrdinalIgnoreCase))
            {
                CliOutputFormatter.WriteError("This writes test components into the configured database. Add --confirm-test-data.", jsonMode, "CLI_ARGUMENT");
                return 2;
            }
            var count = int.TryParse(CliOutputFormatter.GetArgValue(args, "--count"), out var c) ? Math.Clamp(c, 100, 100000) : 10000;
            await using var conn = await dbFactory.OpenConnectionAsync();
            var catId = await conn.ExecuteScalarAsync<long>("SELECT TOP 1 Id FROM dbo.Categories ORDER BY Id ASC");

            // Use high-throughput native SqlBulkCopy for MSSQL benchmark dataset seeding
            var table = new DataTable();
            table.Columns.Add("ComponentCode", typeof(string));
            table.Columns.Add("InternalPartNumber", typeof(string));
            table.Columns.Add("ManufacturerPartNumber", typeof(string));
            table.Columns.Add("Sku", typeof(string));
            table.Columns.Add("Name", typeof(string));
            table.Columns.Add("CategoryId", typeof(long));
            table.Columns.Add("MountingType", typeof(string));
            table.Columns.Add("LifecycleStatus", typeof(string));
            table.Columns.Add("RohsStatus", typeof(string));
            table.Columns.Add("ReachStatus", typeof(string));
            table.Columns.Add("MinimumStock", typeof(int));
            table.Columns.Add("TargetStock", typeof(int));
            table.Columns.Add("ReorderLevel", typeof(int));
            table.Columns.Add("UnitCost", typeof(decimal));
            table.Columns.Add("Currency", typeof(string));
            table.Columns.Add("TagsJson", typeof(string));
            table.Columns.Add("Status", typeof(string));
            table.Columns.Add("CreatedAt", typeof(DateTime));
            table.Columns.Add("UpdatedAt", typeof(DateTime));

            var now = DateTime.UtcNow;
            var prefix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            for (var i = 1; i <= count; i++)
            {
                var k = i.ToString("D6");
                table.Rows.Add($"RM-{prefix}{k}", $"IPN-{prefix}{k}", $"RES-BENCH-{prefix}-{k}", $"CMP-{prefix}{k}", $"Benchmark Resistor {k}",
                    catId, "SMD", "Active", "Compliant", "Compliant", 10, 100, 20, 0.0125m, "USD", "[]", "Active", now, now);
            }

            using var bulk = new SqlBulkCopy(conn)
            {
                DestinationTableName = "dbo.Components",
                BatchSize = 2000,
                BulkCopyTimeout = 120
            };
            foreach (DataColumn col in table.Columns)
                bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);

            await bulk.WriteToServerAsync(table);
            if (jsonMode) CliOutputFormatter.WriteJson(new { seeded = count, method = "SqlBulkCopy" });
            else Console.WriteLine($"Seeded {count} benchmark components via SqlBulkCopy.");
            return 0;
        }

        if (sub == "test")
        {
            if (!dbFactory.IsConfigured)
            {
                CliOutputFormatter.WriteError("ConnectionStrings.ReelManager is not configured.", jsonMode);
                return 1;
            }
            var res = await schema.TestConnectionAsync(dbFactory.ConnectionString);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Success ? $"Connected: {res.DatabaseName} ({res.ServerEdition}, compat {res.CompatibilityLevel})" : $"Failed: {res.ErrorMessage}");
            return res.Success ? 0 : 1;
        }

        if (sub == "migrate")
        {
            if (!dbFactory.IsConfigured)
            {
                CliOutputFormatter.WriteError("ConnectionStrings.ReelManager is not configured.", jsonMode);
                return 1;
            }
            var res = await schema.ApplyUpdateScriptsAsync(dbFactory.ConnectionString);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Success ? $"Migration succeeded ({res.Scripts.Count(s => s.Applied)} applied)." : $"Migration failed: {res.ErrorMessage}");
            return res.Success ? 0 : 1;
        }

        if (sub == "validate")
        {
            var validation = await schema.ValidateScriptsAsync();
            if (jsonMode) CliOutputFormatter.WriteJson(validation);
            else Console.WriteLine(validation.ErrorMessage ?? $"Validated {validation.Scripts.Count} scripts.");
            return validation.Success ? 0 : 1;
        }
        if (sub is not ("status" or "info")) return Unknown(jsonMode);
        var status = await schema.GetSchemaStatusAsync();
        if (jsonMode) CliOutputFormatter.WriteJson(status);
        else Console.WriteLine($"Microsoft SQL Server | Database: {status.DatabaseName ?? "N/A"} | Edition: {status.ServerEdition ?? "N/A"} | Installed: {status.IsInstalled} | Scripts: {status.AppliedScriptCount}");
        return status.IsInstalled ? 0 : 1;
    }

    private static async Task<int> RunBackupAsync(string sub, string[] args, IServiceProvider services, bool jsonMode)
    {
        var backup = services.GetRequiredService<BackupService>();
        if (sub == "create")
        {
            var res = await backup.CreateBackupAsync(null, CancellationToken.None);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Succeeded ? "SQL Server backup created and verified." : $"Backup failed: {res.Message}");
            return res.Succeeded ? 0 : 1;
        }
        if (sub == "verify" && long.TryParse(CliOutputFormatter.GetArgValue(args, "--id"), out var verifyId))
        {
            var res = await backup.VerifyBackupAsync(verifyId, CancellationToken.None);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Succeeded ? "Backup verified." : $"Verify failed: {res.Message}");
            return res.Succeeded ? 0 : 1;
        }
        if (sub == "delete" && long.TryParse(CliOutputFormatter.GetArgValue(args, "--id"), out var deleteId))
        {
            var res = await backup.DeleteBackupAsync(deleteId, CancellationToken.None);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Succeeded ? "Backup deleted." : $"Delete failed: {res.Message}");
            return res.Succeeded ? 0 : 1;
        }
        if (sub == "restore" && long.TryParse(CliOutputFormatter.GetArgValue(args, "--id"), out var restoreId))
        {
            if (CliOutputFormatter.GetArgValue(args, "--confirm") != $"RESTORE-{restoreId}")
            {
                CliOutputFormatter.WriteError("Restore requires --confirm RESTORE-<id>.", jsonMode, "CLI_ARGUMENT");
                return 2;
            }
            var res = await backup.ValidateAndRestoreBackupAsync(restoreId, CancellationToken.None);
            if (jsonMode) CliOutputFormatter.WriteJson(res);
            else Console.WriteLine(res.Succeeded ? "Database restored and verified." : $"Restore failed: {res.Message}");
            return res.Succeeded ? 0 : 1;
        }
        if (sub != "list") return Unknown(jsonMode);
        var list = await backup.ListBackupsAsync(CancellationToken.None);
        CliOutputFormatter.WriteJson(list.Data ?? Array.Empty<object>());
        return 0;
    }

    private static async Task<int> RunUpdateAsync(IServiceProvider services)
    {
        var updates = services.GetRequiredService<UpdateCenterService>();
        var res = await updates.CheckForUpdatesAsync(CancellationToken.None);
        if (!res.Succeeded) { CliOutputFormatter.WriteError("Update check failed.", true); return 1; }
        CliOutputFormatter.WriteJson(res.Data ?? new { });
        return 0;
    }

    private static string Prompt(string label)
    {
        Console.Write($"{label}: ");
        return Console.ReadLine()?.Trim() ?? string.Empty;
    }

    private static string PromptSecret(string label)
    {
        Console.Write($"{label}: ");
        var sb = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); break; }
            if (key.Key == ConsoleKey.Backspace && sb.Length > 0) sb.Length--;
            else if (!char.IsControl(key.KeyChar)) sb.Append(key.KeyChar);
        }
        return sb.ToString();
    }
}
