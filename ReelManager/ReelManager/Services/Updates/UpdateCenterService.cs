namespace ReelManager.Services.Updates;

public sealed class UpdateCenterService : BaseService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<ApplicationOptions> _appOptions;
    private readonly IOptionsMonitor<UpdateOptions> _updateOptions;

    public UpdateCenterService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<ApplicationOptions> appOptions,
        IOptionsMonitor<UpdateOptions> updateOptions)
    {
        _httpClientFactory = httpClientFactory;
        _appOptions = appOptions;
        _updateOptions = updateOptions;
    }

    public async Task<ServiceResult<object>> CheckForUpdatesAsync(CancellationToken ct)
    {
        var current = _appOptions.CurrentValue.Version;
        var opts = _updateOptions.CurrentValue;
        if (!opts.Enabled)
            return Success<object>(new { Enabled = false, CurrentVersion = current, UpdateAvailable = false, Channel = "Stable" });
        try
        {
            var client = _httpClientFactory.CreateClient("GitHubUpdates");
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"ReelManager/{current}");
            client.Timeout = TimeSpan.FromSeconds(10);

            var url = $"https://api.github.com/repos/{opts.Repository}/releases/latest";
            using var resp = await client.GetAsync(url, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString()?.TrimStart('v', 'V') : null;
            if (!Version.TryParse(tag, out var latest) || !Version.TryParse(current, out var installed))
                return Failure<object>("UPDATE_UNAVAILABLE", "Release version unavailable.", 503);
            var notes = doc.RootElement.TryGetProperty("body", out var b) ? b.GetString() : null;
            var htmlUrl = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() : null;

            return Success<object>(new
            {
                Enabled = true,
                CurrentVersion = current,
                LatestVersion = tag,
                UpdateAvailable = latest > installed,
                ReleaseNotes = notes,
                ReleaseUrl = htmlUrl,
                Channel = "Stable",
                CheckedAtUtc = DateTime.UtcNow
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            return Failure<object>("UPDATE_UNAVAILABLE", "Release information is temporarily unavailable.", 503);
        }
    }
}
