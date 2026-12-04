namespace ReelManager.Infrastructure.CLI.Output;

public static class CliOutputFormatter
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static void WriteJson(object payload) =>
        Console.WriteLine(JsonSerializer.Serialize(payload, Indented));

    public static void WriteError(string message, bool jsonMode)
    {
        if (jsonMode)
            Console.WriteLine(JsonSerializer.Serialize(new { success = false, error = message }));
        else
            Console.Error.WriteLine($"Error: {message}");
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
