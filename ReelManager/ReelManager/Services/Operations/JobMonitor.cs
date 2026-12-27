using System.Collections.Concurrent;

namespace ReelManager.Services.Operations;

public sealed record JobState(string Name, DateTime LastRunUtc, DateTime? LastSuccessUtc, bool Healthy);

/// <summary>Last outcome of each background task of this process, shown in the health panel.</summary>
public sealed class JobMonitor
{
    private readonly ConcurrentDictionary<string, JobState> _states = new();

    public IReadOnlyList<JobState> States => _states.Values.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    public void Success(string job) => _states[job] = new(job, DateTime.UtcNow, DateTime.UtcNow, true);
    public void Failure(string job) => _states.AddOrUpdate(job, _ => new(job, DateTime.UtcNow, null, false),
        (_, old) => old with { LastRunUtc = DateTime.UtcNow, Healthy = false });
}
