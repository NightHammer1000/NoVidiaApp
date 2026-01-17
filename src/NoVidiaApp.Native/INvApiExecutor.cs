using NvAPIWrapper.DRS;

namespace NoVidiaApp.Native;

/// <summary>
/// Provides thread-safe asynchronous execution of NvAPI operations.
/// All operations are serialized to a single dedicated worker thread to ensure
/// NvAPI thread-safety requirements are met and session access is single-threaded.
/// </summary>
/// <remarks>
/// This interface is the primary entry point for all NVIDIA driver settings (DRS) operations.
/// By serializing calls to a single thread, it prevents race conditions and crashes that can
/// occur when multiple threads access the underlying native NvAPI simultaneously.
/// </remarks>
public interface INvApiExecutor : IDisposable
{
    /// <summary>
    /// Gets whether NVAPI is available and functional on this system.
    /// Thread-safe and cached by the implementation.
    /// </summary>
    /// <value>
    /// <c>true</c> if an NVIDIA GPU is detected and the driver supports NVAPI; otherwise, <c>false</c>.
    /// </value>
    bool IsAvailable { get; }

    /// <summary>
    /// Enqueues an operation that returns a value to be executed on the NvAPI thread.
    /// Thread-safe; work is serialized and executed in submission order.
    /// </summary>
    /// <typeparam name="T">The type of the result returned by the operation.</typeparam>
    /// <param name="work">The work to execute with the DRS session. The session is managed by the executor.</param>
    /// <param name="ct">Cancellation token to cancel the operation before or during execution.</param>
    /// <returns>A task representing the asynchronous operation with the result of type <typeparamref name="T"/>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the executor has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown if the operation is cancelled via <paramref name="ct"/>.</exception>
    /// <remarks>
    /// The <paramref name="work"/> delegate should not perform long-running non-NvAPI tasks to avoid blocking other queued operations.
    /// </remarks>
    Task<T> EnqueueAsync<T>(Func<DriverSettingsSession, T> work, CancellationToken ct = default);

    /// <summary>
    /// Enqueues an operation to be executed on the NvAPI thread.
    /// Thread-safe; work is serialized and executed in submission order.
    /// </summary>
    /// <param name="work">The work to execute with the DRS session. The session is managed by the executor.</param>
    /// <param name="ct">Cancellation token to cancel the operation before or during execution.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the executor has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown if the operation is cancelled via <paramref name="ct"/>.</exception>
    /// <remarks>
    /// Use this overload for operations that do not return a value, such as modifying settings.
    /// </remarks>
    Task EnqueueAsync(Action<DriverSettingsSession> work, CancellationToken ct = default);

    /// <summary>
    /// Saves all pending driver settings changes asynchronously.
    /// Executed on the serialized NvAPI worker thread.
    /// </summary>
    /// <param name="ct">Cancellation token to cancel the operation.</param>
    /// <returns>A task representing the save operation.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the executor has been disposed.</exception>
    /// <remarks>
    /// This method calls <see cref="DriverSettingsSession.Save()"/> on the underlying session.
    /// Changes made via <see cref="EnqueueAsync"/> are not persistent until this is called.
    /// </remarks>
    Task SaveAsync(CancellationToken ct = default);

    /// <summary>
    /// Invalidates the current session, forcing a fresh session on next access.
    /// Use this after external changes to driver settings or to recover from errors.
    /// Executed on the serialized NvAPI worker thread.
    /// </summary>
    /// <param name="ct">Cancellation token to cancel the operation.</param>
    /// <returns>A task representing the invalidation operation.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the executor has been disposed.</exception>
    /// <remarks>
    /// Invalidation disposes the current <see cref="DriverSettingsSession"/>. A new one will be
    /// automatically created when the next work item is executed.
    /// </remarks>
    Task InvalidateAsync(CancellationToken ct = default);
}
