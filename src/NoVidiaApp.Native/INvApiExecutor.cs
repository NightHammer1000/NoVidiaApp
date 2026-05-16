namespace NoVidiaApp.Native;

/// <summary>
/// Provides thread-safe asynchronous execution of NvAPI operations.
/// </summary>
public interface INvApiExecutor : IDisposable
{
    bool IsAvailable { get; }
    Task<T> EnqueueAsync<T>(Func<NvApiSession, T> work, CancellationToken ct = default);
    Task EnqueueAsync(Action<NvApiSession> work, CancellationToken ct = default);
    Task SaveAsync(CancellationToken ct = default);
    Task InvalidateAsync(CancellationToken ct = default);
}
