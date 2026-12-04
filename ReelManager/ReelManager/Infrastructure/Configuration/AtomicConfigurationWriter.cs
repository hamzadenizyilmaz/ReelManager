using System.Text;
using System.Text.Json.Nodes;

namespace ReelManager.Infrastructure.Configuration;

/// <summary>
/// Thread-safe, atomic writer for the single appsettings.json file.
/// Validates JSON before committing, writes to a sibling temporary file, flushes to disk,
/// and atomically replaces appsettings.json so crashes never leave truncated/corrupt JSON.
/// Preserves unknown user properties intact.
/// </summary>
public sealed class AtomicConfigurationWriter
{
    private static readonly JsonSerializerOptions PrettyOptions = new() { WriteIndented = true };
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public async Task<JsonObject> ReadAsync(string filePath, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            return await ReadUnlockedAsync(filePath, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<JsonObject> MutateAsync(string filePath, Func<JsonObject, Task> mutator, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            var doc = await ReadUnlockedAsync(filePath, ct);
            await mutator(doc);

            var serialized = doc.ToJsonString(PrettyOptions) + Environment.NewLine;

            // Validate round-trip parse before touching disk
            using var verifyDoc = JsonDocument.Parse(serialized);
            if (verifyDoc.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Configuration root must be a JSON object.");

            var dir = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
            Directory.CreateDirectory(dir);
            var tmpPath = Path.Combine(dir, $".appsettings.{Guid.NewGuid():N}.tmp");

            await using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, useAsync: true))
            await using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                await writer.WriteAsync(serialized.AsMemory(), ct);
                await writer.FlushAsync(ct);
                await fs.FlushAsync(ct);
            }

            File.Move(tmpPath, filePath, overwrite: true);
            RestrictPermissions(filePath);
            return doc;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static async Task<JsonObject> ReadUnlockedAsync(string filePath, CancellationToken ct)
    {
        if (!File.Exists(filePath))
            return new JsonObject();

        var text = await File.ReadAllTextAsync(filePath, ct);
        var node = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        return node as JsonObject ?? throw new InvalidOperationException("appsettings.json must contain a valid JSON object.");
    }

    private static void RestrictPermissions(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            try
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch
            {
                // Ignore on filesystems without POSIX mode support
            }
        }
    }
}
