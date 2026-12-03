using System.Collections.Concurrent;

namespace VSCodeCompanion.Core;

public interface IGitStatusReader
{
    Task<GitStatus> ReadAsync(string path, CancellationToken token);
}

// Cache is session-only. Per-path locks prevent duplicate reads; the global gate bounds subprocesses.
public sealed class GitStatusService(IGitStatusReader reader, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim processes = new(4, 4);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> pathGates = new(ProjectPaths.Comparer);
    private readonly ConcurrentDictionary<string, GitStatus> cache = new(ProjectPaths.Comparer);
    public TimeSpan Freshness { get; } = TimeSpan.FromSeconds(30);

    public GitStatus? Cached(string path) => cache.GetValueOrDefault(ProjectPaths.Normalize(path));
    public bool IsFresh(string path) => Cached(path)?.CheckedUtc is { } time && clock.GetUtcNow() - time < Freshness;

    public async Task<GitStatus> GetAsync(string path, bool force, CancellationToken token)
    {
        path = ProjectPaths.Normalize(path);
        var gate = pathGates.GetOrAdd(path, _ => new(1, 1));
        await gate.WaitAsync(token);
        try
        {
            if (!force && IsFresh(path)) return cache[path];
            await processes.WaitAsync(token);
            try
            {
                var status = await Task.Run(() => reader.ReadAsync(path, token), token);
                token.ThrowIfCancellationRequested();
                status = status with { CheckedUtc = clock.GetUtcNow() };
                cache[path] = status;
                return status;
            }
            finally { processes.Release(); }
        }
        finally { gate.Release(); }
    }
}

