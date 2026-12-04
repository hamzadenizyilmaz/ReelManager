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
        try
        {
            var client = _httpClientFactory.CreateClient("GitHubUpdates");
            client.DefaultRequestHeaders.UserAgent.ParseAdd($"ReelManager/{current}");
            client.Timeout = TimeSpan.FromSeconds(10);

            var url = $"https://api.github.com/repos/{opts.Repository}/releases/latest";
            using var resp = await client.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                return Success<object>(new
                {
                    CurrentVersion = current,
                    LatestVersion = current,
                    UpdateAvailable = false,
                    Channel = opts.ReleaseChannel,
                    Repository = opts.Repository,
                    CheckedAtUtc = DateTime.UtcNow,
                    Note = $"GitHub Releases returned HTTP {(int)resp.StatusCode}."
                });
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString()?.TrimStart('v') ?? current : current;
            var notes = doc.RootElement.TryGetProperty("body", out var b) ? b.GetString() : null;
            var htmlUrl = doc.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() : null;

            return Success<object>(new
            {
                CurrentVersion = current,
                LatestVersion = tag,
                UpdateAvailable = !string.Equals(current, tag, StringComparison.OrdinalIgnoreCase),
                ReleaseNotes = notes,
                ReleaseUrl = htmlUrl,
                Channel = opts.ReleaseChannel,
                CheckedAtUtc = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            return Success<object>(new
            {
                CurrentVersion = current,
                LatestVersion = current,
                UpdateAvailable = false,
                Channel = opts.ReleaseChannel,
                CheckedAtUtc = DateTime.UtcNow,
                Note = $"Update check could not reach GitHub: {ex.Message}"
            });
        }
    }
}
