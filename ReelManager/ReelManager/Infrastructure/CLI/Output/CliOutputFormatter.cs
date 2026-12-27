namespace ReelManager.Infrastructure.CLI.Output;

public static class CliOutputFormatter
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static void WriteJson(object payload) =>
        Console.WriteLine(JsonSerializer.Serialize(payload, Indented));

    /// <summary>Errors go to standard error. In JSON mode standard output still holds exactly one document.</summary>
    public static void WriteError(string message, bool jsonMode, string code = "CLI_FAILED")
    {
        var id = ErrorCatalog.Find(code)?.Id;
        if (jsonMode)
            Console.WriteLine(JsonSerializer.Serialize(new { success = false, code, errorCode = id, error = message }));
        else
            Console.Error.WriteLine($"Error [{id}] {message}");
    }

    public static string? GetArgValue(string[] args, string flag)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
