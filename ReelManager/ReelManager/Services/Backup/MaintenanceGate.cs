namespace ReelManager.Services.Backup;

// Process-local. Other replicas and external writers must be stopped before restore.
public sealed class MaintenanceGate
{
    private readonly Lock _sync = new();
    private int _active;
    private bool _exclusive;
    private bool _recoveryRequired;

    public bool TryEnter()
    {
        lock (_sync)
        {
            if (_exclusive || _recoveryRequired) return false;
            _active++;
            return true;
        }
    }

    public void Exit()
    {
        lock (_sync)
        {
            if (_active <= 0) throw new InvalidOperationException("No maintenance lease.");
            _active--;
            if (_active == 0) _exclusive = false;
        }
    }

    /// <summary>
    /// Blocks new work, then waits for running requests to finish. The caller must hold one lease itself.
    /// </summary>
    public async Task<bool> TryPromoteAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        lock (_sync)
        {
            if (_active < 1 || _exclusive || _recoveryRequired) return false;
            _exclusive = true;
        }
        var deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        try
        {
            while (true)
            {
                lock (_sync)
                {
                    if (_active == 1) return true;
                    if (Environment.TickCount64 >= deadline) { _exclusive = false; return false; }
                }
                await Task.Delay(25, ct);
            }
        }
        catch (OperationCanceledException)
        {
            lock (_sync) _exclusive = false;
            throw;
        }
    }

    // Leave the application unavailable on an interrupted restore or failed integrity check.
    internal void RequireRecovery(bool value)
    {
        lock (_sync) _recoveryRequired = value;
    }
}
