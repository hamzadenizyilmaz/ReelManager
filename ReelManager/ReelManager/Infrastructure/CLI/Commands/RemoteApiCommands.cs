using System.Net.Http.Headers;
using ReelManager.Infrastructure.CLI.Output;

namespace ReelManager.Infrastructure.CLI.Commands;

public static class RemoteApiCommands
{
    public static async Task<int> ExecuteAsync(string cmd, string sub, string[] args, IServiceProvider services)
    {
        var cliOpts = services.GetRequiredService<IOptionsMonitor<CliOptions>>().CurrentValue;
        var baseUrl = (CliOutputFormatter.GetArgValue(args, "--server") ?? "http://localhost:5080").TrimEnd('/');
        var token = CliOutputFormatter.GetArgValue(args, "--token");
        var apiKey = CliOutputFormatter.GetArgValue(args, "--api-key");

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
            _ => "/api/system/health"
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Clamp(cliOpts.RequestTimeoutSeconds, 5, 300)) };
        if (!string.IsNullOrWhiteSpace(token))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        else if (!string.IsNullOrWhiteSpace(apiKey))
            http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

        using var resp = await http.GetAsync(baseUrl + endpoint);
        var body = await resp.Content.ReadAsStringAsync();
        Console.WriteLine(body);
        return resp.IsSuccessStatusCode ? 0 : 1;
    }
}
