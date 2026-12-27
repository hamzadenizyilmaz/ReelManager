using System.Net.Http.Headers;
using ReelManager.Infrastructure.CLI.Output;

namespace ReelManager.Infrastructure.CLI.Commands;

public static class RemoteApiCommands
{
    public static async Task<int> ExecuteAsync(string cmd, string sub, string[] args, IServiceProvider services)
    {
        var cliOpts = services.GetRequiredService<IOptionsMonitor<CliOptions>>().CurrentValue;
        var baseUrl = (CliOutputFormatter.GetArgValue(args, "--server") ?? "http://localhost:5080").TrimEnd('/');
        // Arguments are visible in process lists and shell history. The -env forms name a variable instead.
        string? Secret(string flag) => CliOutputFormatter.GetArgValue(args, flag + "-env") is string variable
            ? Environment.GetEnvironmentVariable(variable) : CliOutputFormatter.GetArgValue(args, flag);
        var token = Secret("--token");
        var apiKey = Secret("--api-key");

        var endpoint = (cmd, sub) switch
        {
            ("server", "status") => "/api/system/health",
            ("component", "list") => "/api/components",
            ("component", "search") => $"/api/components/search?search={Uri.EscapeDataString(CliOutputFormatter.GetArgValue(args, "--q") ?? "")}",
            ("reel", "list") => "/api/reels",
            ("warehouse", "list") => "/api/warehouses",
            ("location", "list") => "/api/locations",
            ("stock", "movements") => "/api/stock/movements",
            ("bom", "list") => "/api/bom",
            ("production", "list") => "/api/production/orders",
            ("project", "list") => "/api/projects",
            ("supplier", "list") => "/api/suppliers",
            ("procurement", "list") => "/api/purchase-orders",
            ("stock", "list") => "/api/inventory",
            ("auth", "status") => "/api/account",
            _ => null
        };

        if (endpoint is null || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            !(uri.Scheme == "https" || (uri.IsLoopback && uri.Scheme == "http")) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
        {
            CliOutputFormatter.WriteError("Invalid command or server URL. Remote servers require HTTPS.", args.Contains("--json"), "SERVER_URL");
            return 2;
        }
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(Math.Clamp(cliOpts.RequestTimeoutSeconds, 5, 300)) };
        if (!string.IsNullOrWhiteSpace(token))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        else if (!string.IsNullOrWhiteSpace(apiKey))
            http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

        HttpResponseMessage resp;
        try { resp = await http.GetAsync(baseUrl + endpoint); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            CliOutputFormatter.WriteError("The server cannot be reached.", args.Contains("--json"), ex is TaskCanceledException ? "REQUEST_TIMEOUT" : "NETWORK_ERROR");
            return 1;
        }
        using var disposal = resp;
        var body = await resp.Content.ReadAsStringAsync();
        Console.WriteLine(body);
        return resp.IsSuccessStatusCode ? 0 : 1;
    }
}
