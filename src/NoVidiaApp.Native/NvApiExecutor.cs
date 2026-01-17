using System.Threading.Channels;
using NvAPIWrapper.DRS;
using NvAPIWrapper.Native.Exceptions;


namespace NoVidiaApp.Native;

/// <summary>
/// Thread-safe executor for NvAPI operations using a dedicated worker thread.
/// All NvAPI calls are serialized through a <see cref="Channel{T}"/> to ensure thread safety
/// and compliance with NVAPI's single-threaded session requirements.
/// </summary>
/// <remarks>
/// <para>
/// This implementation uses a producer-consumer pattern with a dedicated background thread.
/// Callers "produce" work items by calling <see cref="EnqueueAsync{T}"/>, which are then
/// "consumed" and executed sequentially by the background thread.
/// </para>
/// <para>
/// The executor maintains a single <see cref="DriverSettingsSession"/> instance which is
/// automatically created on demand and kept open until disposed or invalidated.
/// </para>
/// </remarks>
public sealed class NvApiExecutor : INvApiExecutor
{
    /// <summary>
    /// Channel used to serialize work items from multiple callers to the single worker thread.
    /// Thread-safe for concurrent writers and a single reader.
    /// </summary>
    private readonly Channel<WorkItem> _channel;
    /// <summary>
    /// Dedicated background thread that executes all NvAPI work in order.
    /// Owns the NVAPI session to satisfy thread-safety requirements.
    /// </summary>
    private readonly Thread _workerThread;
    /// <summary>
    /// Signals worker shutdown and participates in linked cancellation for queued work.
    /// </summary>
    private readonly CancellationTokenSource _shutdownCts;
    /// <summary>
    /// Current driver settings session owned by the worker thread.
    /// Access must be serialized through the worker loop.
    /// </summary>
    private DriverSettingsSession? _session;
    /// <summary>
    /// Indicates whether the executor has been disposed.
    /// </summary>
    private bool _disposed;
    /// <summary>
    /// Cached availability result to avoid repeated NVAPI initialization checks.
    /// </summary>
    private bool? _isAvailable;

    /// <summary>
    /// Initializes a new instance of the <see cref="NvApiExecutor"/> class.
    /// Starts the background worker thread immediately.
    /// </summary>
    public NvApiExecutor()
    {
        _channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        _shutdownCts = new CancellationTokenSource();

        _workerThread = new Thread(WorkerLoop)
        {
            Name = "NvApiExecutor",
            IsBackground = true
        };
        _workerThread.Start();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This property is thread-safe. The result is cached after the first check.
    /// </remarks>
    public bool IsAvailable
    {
        get
        {
            if (_isAvailable.HasValue)
            {
                return _isAvailable.Value;
            }

            _isAvailable = NvidiaDriverInfo.IsAvailable;
            return _isAvailable.Value;
        }
    }


    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// var profileName = await executor.EnqueueAsync(session => {
    ///     return session.CurrentGlobalProfile.Name;
    /// });
    /// </code>
    /// </example>
    public Task<T> EnqueueAsync<T>(Func<DriverSettingsSession, T> work, CancellationToken ct = default)
    {
        return EnqueueCore<T>(session => work(session!), ct, skipSessionCreation: false);
    }

    /// <inheritdoc/>
    /// <example>
    /// <code>
    /// await executor.EnqueueAsync(session => {
    ///     var profile = session.FindProfileByName("Base Profile");
    ///     profile.SetSetting(0x1095DEF8, 1); // Power Management Mode
    /// });
    /// </code>
    /// </example>
    public Task EnqueueAsync(Action<DriverSettingsSession> work, CancellationToken ct = default)
    {
        return EnqueueCore<object?>(session =>
        {
            work(session!);
            return null;
        }, ct, skipSessionCreation: false);
    }

    /// <inheritdoc/>
    public Task SaveAsync(CancellationToken ct = default)
    {
        return EnqueueAsync(session => session.Save(), ct);
    }

    /// <inheritdoc/>
    public Task InvalidateAsync(CancellationToken ct = default)
    {
        return EnqueueCore<object?>(_ =>
        {
            DisposeSession();
            return null;
        }, ct, skipSessionCreation: true);
    }

    /// <summary>
    /// Enqueues work onto the serialized NvAPI worker queue.
    /// Thread-safe for concurrent callers; all work executes on the dedicated worker thread.
    /// </summary>
    /// <typeparam name="T">The type of the work result.</typeparam>
    /// <param name="work">Delegate executed on the worker thread.</param>
    /// <param name="ct">Cancellation token for the enqueued work.</param>
    /// <param name="skipSessionCreation">Whether to skip session creation for this work item.</param>
    /// <returns>A task that completes when the work has finished.</returns>
    /// <exception cref="ObjectDisposedException">Thrown if the executor has been disposed.</exception>
    private Task<T> EnqueueCore<T>(Func<DriverSettingsSession?, T> work, CancellationToken ct, bool skipSessionCreation)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _shutdownCts.Token);

        var workItem = new WorkItem(
            session =>
            {
                if (linkedCts.Token.IsCancellationRequested)
                {
                    tcs.TrySetCanceled(linkedCts.Token);
                    return;
                }

                try
                {
                    var result = work(session);
                    tcs.TrySetResult(result);
                }
                catch (OperationCanceledException ex)
                {
                    tcs.TrySetCanceled(ex.CancellationToken);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            },
            linkedCts,
            skipSessionCreation: skipSessionCreation);

        if (!_channel.Writer.TryWrite(workItem))
        {
            linkedCts.Dispose();
            tcs.TrySetException(new ObjectDisposedException(nameof(NvApiExecutor)));
        }

        return tcs.Task;
    }


    /// <summary>
    /// Releases all resources used by the <see cref="NvApiExecutor"/>.
    /// Signals the worker thread to shut down and disposes the NVAPI session.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // Signal shutdown and close the channel
        _shutdownCts.Cancel();
        _channel.Writer.Complete();

        // Wait for worker thread to finish (with timeout)
        if (_workerThread.IsAlive)
        {
            _workerThread.Join(TimeSpan.FromSeconds(5));
        }

        // Dispose the session on the current thread (worker should be done)
        DisposeSession();
        _shutdownCts.Dispose();
    }

    /// <summary>
    /// Worker thread entry point that drains the channel and executes items sequentially.
    /// Ensures that all NvAPI calls are made from a single thread for safety.
    /// </summary>
    private void WorkerLoop()
    {
        try
        {
            while (!_shutdownCts.Token.IsCancellationRequested)
            {
                WorkItem workItem;
                try
                {
                    // Blocking wait for next work item
                    if (!_channel.Reader.TryRead(out workItem!))
                    {
                        // Use synchronous wait with cancellation
                        var waitTask = _channel.Reader.WaitToReadAsync(_shutdownCts.Token).AsTask();
                        waitTask.Wait(_shutdownCts.Token);

                        if (!_channel.Reader.TryRead(out workItem!))
                        {
                            continue;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ChannelClosedException)
                {
                    break;
                }

                try
                {
                    // Ensure session exists (unless this is an invalidation request)
                    if (!workItem.SkipSessionCreation)
                    {
                        EnsureSession();
                    }

                    // Execute the work - pass session even if null for invalidation
                    workItem.Execute(_session);
                }
                catch (NVIDIAApiException ex)
                {
                    // Log or handle NVAPI-specific errors
                    // The exception will be captured by the TCS in the work item
                    System.Diagnostics.Debug.WriteLine($"NvAPI error in worker: {ex.Message}");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Unexpected error in NvAPI worker: {ex.Message}");
                }
                finally
                {
                    workItem.LinkedCts?.Dispose();
                }
            }
        }
        finally
        {
            // Drain remaining work items and cancel them properly
            while (_channel.Reader.TryRead(out var remainingItem))
            {
                // Cancel first, then dispose - this signals the TCS
                remainingItem.LinkedCts?.Cancel();
                remainingItem.LinkedCts?.Dispose();
            }
        }
    }

    /// <summary>
    /// Ensures the worker thread has a loaded driver settings session.
    /// Must only be called from the worker thread.
    /// </summary>
    private void EnsureSession()
    {
        if (_session is null)
        {
            _session = DriverSettingsSession.CreateAndLoad();
        }
    }

    /// <summary>
    /// Disposes the current driver settings session and clears the cache.
    /// Must only be called from the worker thread or after shutdown.
    /// </summary>
    private void DisposeSession()
    {
        if (_session is not null)
        {
            try
            {
                _session.Dispose();
            }
            catch (NVIDIAApiException)
            {
                // Ignore disposal errors
            }
            finally
            {
                _session = null;
            }
        }
    }

    /// <summary>
    /// Represents a unit of work to be executed on the NvAPI thread.
    /// </summary>
    private sealed class WorkItem
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="WorkItem"/> class.
        /// </summary>
        /// <param name="execute">Delegate to execute on the worker thread.</param>
        /// <param name="linkedCts">Linked cancellation source for the work item.</param>
        /// <param name="skipSessionCreation">Whether to skip session creation before execution.</param>
        public WorkItem(
            Action<DriverSettingsSession?> execute,
            CancellationTokenSource? linkedCts = null,
            bool skipSessionCreation = false)
        {
            Execute = execute;
            LinkedCts = linkedCts;
            SkipSessionCreation = skipSessionCreation;
        }

        /// <summary>
        /// Gets the delegate executed on the worker thread.
        /// </summary>
        public Action<DriverSettingsSession?> Execute { get; }
        /// <summary>
        /// Gets the linked cancellation source for this work item.
        /// </summary>
        public CancellationTokenSource? LinkedCts { get; }
        /// <summary>
        /// Gets a value indicating whether session creation should be skipped.
        /// </summary>
        public bool SkipSessionCreation { get; }
    }
}
