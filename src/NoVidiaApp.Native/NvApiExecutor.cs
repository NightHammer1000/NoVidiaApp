using System.Text;
using System.Threading.Channels;

namespace NoVidiaApp.Native;

/// <summary>
/// Thread-safe executor for NvAPI operations using a dedicated worker thread.
/// Uses NPI's direct NVAPI wrapper for driver settings operations.
/// </summary>
public sealed class NvApiExecutor : INvApiExecutor
{
    private readonly Channel<WorkItem> _channel;
    private readonly Thread _workerThread;
    private readonly CancellationTokenSource _shutdownCts;

    /// <summary>Session handle owned by the worker thread.</summary>
    private IntPtr _sessionHandle;

    private bool _disposed;
    private bool? _isAvailable;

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

    public bool IsAvailable
    {
        get
        {
            if (_isAvailable.HasValue)
                return _isAvailable.Value;

            _isAvailable = NvidiaDriverInfo.IsAvailable;
            return _isAvailable.Value;
        }
    }

    public Task<T> EnqueueAsync<T>(Func<NvApiSession, T> work, CancellationToken ct = default)
    {
        return EnqueueCore<T>(session => work(session), ct, skipSessionCreation: false);
    }

    public Task EnqueueAsync(Action<NvApiSession> work, CancellationToken ct = default)
    {
        return EnqueueCore<object?>(session =>
        {
            work(session);
            return null;
        }, ct, skipSessionCreation: false);
    }

    public Task SaveAsync(CancellationToken ct = default)
    {
        return EnqueueAsync(session => session.Save(), ct);
    }

    public Task InvalidateAsync(CancellationToken ct = default)
    {
        return EnqueueCore<object?>(_ =>
        {
            DisposeSession();
            return null;
        }, ct, skipSessionCreation: true);
    }

    private Task<T> EnqueueCore<T>(Func<NvApiSession, T> work, CancellationToken ct, bool skipSessionCreation)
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _shutdownCts.Cancel();
        _channel.Writer.Complete();

        if (_workerThread.IsAlive)
            _workerThread.Join(TimeSpan.FromSeconds(5));

        DisposeSession();
        _shutdownCts.Dispose();
    }

    private void WorkerLoop()
    {
        try
        {
            while (!_shutdownCts.Token.IsCancellationRequested)
            {
                WorkItem workItem;
                try
                {
                    if (!_channel.Reader.TryRead(out workItem!))
                    {
                        var waitTask = _channel.Reader.WaitToReadAsync(_shutdownCts.Token).AsTask();
                        waitTask.Wait(_shutdownCts.Token);

                        if (!_channel.Reader.TryRead(out workItem!))
                            continue;
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (ChannelClosedException) { break; }

                try
                {
                    if (!workItem.SkipSessionCreation)
                        EnsureSession();

                    var session = new NvApiSession(_sessionHandle);
                    workItem.Execute(session);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"NvAPI error in worker: {ex.Message}");
                }
                finally
                {
                    workItem.LinkedCts?.Dispose();
                }
            }
        }
        finally
        {
            while (_channel.Reader.TryRead(out var remainingItem))
            {
                remainingItem.LinkedCts?.Cancel();
                remainingItem.LinkedCts?.Dispose();
            }
        }
    }

    private void EnsureSession()
    {
        if (_sessionHandle == IntPtr.Zero)
        {
            var status = NvapiDrsWrapper.DRS_CreateSession(ref _sessionHandle);
            if (status != NvAPI_Status.NVAPI_OK)
                throw new InvalidOperationException($"DRS_CreateSession failed: {status}");

            status = NvapiDrsWrapper.DRS_LoadSettings(_sessionHandle);
            if (status != NvAPI_Status.NVAPI_OK)
            {
                NvapiDrsWrapper.DRS_DestroySession(_sessionHandle);
                _sessionHandle = IntPtr.Zero;
                throw new InvalidOperationException($"DRS_LoadSettings failed: {status}");
            }
        }
    }

    private void DisposeSession()
    {
        if (_sessionHandle != IntPtr.Zero)
        {
            try { NvapiDrsWrapper.DRS_DestroySession(_sessionHandle); }
            catch { /* ignore */ }
            finally { _sessionHandle = IntPtr.Zero; }
        }
    }

    private sealed class WorkItem(
        Action<NvApiSession> execute,
        CancellationTokenSource? linkedCts = null,
        bool skipSessionCreation = false)
    {
        public Action<NvApiSession> Execute { get; } = execute;
        public CancellationTokenSource? LinkedCts { get; } = linkedCts;
        public bool SkipSessionCreation { get; } = skipSessionCreation;
    }
}

/// <summary>
/// Lightweight session wrapper providing direct access to NVAPI DRS functions.
/// </summary>
public readonly struct NvApiSession(IntPtr sessionHandle)
{
    public IntPtr Handle { get; } = sessionHandle;

    public void Save()
    {
        var status = NvapiDrsWrapper.DRS_SaveSettings(Handle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_SaveSettings failed: {status}");
    }

    public IntPtr GetGlobalProfile()
    {
        var profileHandle = IntPtr.Zero;
        var status = NvapiDrsWrapper.DRS_GetCurrentGlobalProfile(Handle, ref profileHandle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_GetCurrentGlobalProfile failed: {status}");
        return profileHandle;
    }

    public IntPtr? FindProfileByName(string name)
    {
        var profileHandle = IntPtr.Zero;
        var status = NvapiDrsWrapper.DRS_FindProfileByName(Handle, new StringBuilder(name), ref profileHandle);
        if (status == NvAPI_Status.NVAPI_PROFILE_NOT_FOUND)
            return null;
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_FindProfileByName failed: {status}");
        return profileHandle;
    }

    public string GetProfileName(IntPtr profileHandle)
    {
        var info = new NVDRS_PROFILE { version = NvapiDrsWrapper.NVDRS_PROFILE_VER };
        var status = NvapiDrsWrapper.DRS_GetProfileInfo(Handle, profileHandle, ref info);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_GetProfileInfo failed: {status}");
        return info.profileName ?? "Unknown";
    }

    public uint? GetSetting(IntPtr profileHandle, uint settingId)
    {
        var setting = new NVDRS_SETTING { version = NvapiDrsWrapper.NVDRS_SETTING_VER };
        var status = NvapiDrsWrapper.DRS_GetSetting(Handle, profileHandle, settingId, ref setting);
        if (status == NvAPI_Status.NVAPI_SETTING_NOT_FOUND)
            return null;
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_GetSetting failed: {status}");
        return setting.currentValue.dwordValue;
    }

    public void SetSetting(IntPtr profileHandle, uint settingId, uint value)
    {
        var setting = new NVDRS_SETTING
        {
            version = NvapiDrsWrapper.NVDRS_SETTING_VER,
            settingId = settingId,
            settingType = NVDRS_SETTING_TYPE.NVDRS_DWORD_TYPE,
            settingLocation = NVDRS_SETTING_LOCATION.NVDRS_CURRENT_PROFILE_LOCATION,
            currentValue = new NVDRS_SETTING_UNION { dwordValue = value }
        };

        var status = NvapiDrsWrapper.DRS_SetSetting(Handle, profileHandle, ref setting);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_SetSetting failed: {status}");
    }

    public void DeleteSetting(IntPtr profileHandle, uint settingId)
    {
        var status = NvapiDrsWrapper.DRS_DeleteProfileSetting(Handle, profileHandle, settingId);
        if (status != NvAPI_Status.NVAPI_OK && status != NvAPI_Status.NVAPI_SETTING_NOT_FOUND)
            throw new InvalidOperationException($"DRS_DeleteProfileSetting failed: {status}");
    }

    public IntPtr CreateProfile(string profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

        var newProfile = new NVDRS_PROFILE
        {
            version = NvapiDrsWrapper.NVDRS_PROFILE_VER,
            profileName = profileName,
        };
        var profileHandle = IntPtr.Zero;
        var status = NvapiDrsWrapper.DRS_CreateProfile(Handle, ref newProfile, ref profileHandle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_CreateProfile failed: {status}");
        return profileHandle;
    }

    public void DeleteProfile(IntPtr profileHandle)
    {
        var status = NvapiDrsWrapper.DRS_DeleteProfile(Handle, profileHandle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_DeleteProfile failed: {status}");
    }

    public void CreateApplication(IntPtr profileHandle, string applicationFileName)
    {
        if (string.IsNullOrWhiteSpace(applicationFileName))
            throw new ArgumentException("Application name cannot be empty", nameof(applicationFileName));

        var newApp = new NVDRS_APPLICATION_V4
        {
            version = NvapiDrsWrapper.NVDRS_APPLICATION_VER,
            appName = applicationFileName,
            userFriendlyName = applicationFileName,
            launcher = string.Empty,
            fileInFolder = string.Empty,
            commandLine = string.Empty,
        };
        var status = NvapiDrsWrapper.DRS_CreateApplication(Handle, profileHandle, ref newApp);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_CreateApplication failed: {status}");
    }

    public void RestoreProfileDefaults(IntPtr profileHandle)
    {
        var status = NvapiDrsWrapper.DRS_RestoreProfileDefault(Handle, profileHandle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_RestoreProfileDefault failed: {status}");
    }

    public void RestoreAllDefaults()
    {
        var status = NvapiDrsWrapper.DRS_RestoreAllDefaults(Handle);
        if (status != NvAPI_Status.NVAPI_OK)
            throw new InvalidOperationException($"DRS_RestoreAllDefaults failed: {status}");
    }

     public IEnumerable<IntPtr> EnumerateProfiles()
     {
         uint index = 0;
         while (true)
         {
             var profileHandle = IntPtr.Zero;
             var status = NvapiDrsWrapper.DRS_EnumProfiles(Handle, index, ref profileHandle);
             if (status == NvAPI_Status.NVAPI_END_ENUMERATION)
                 yield break;
             if (status != NvAPI_Status.NVAPI_OK)
                 throw new InvalidOperationException($"DRS_EnumProfiles failed: {status}");
             yield return profileHandle;
             index++;
         }
     }

     public NVDRS_PROFILE GetProfileInfo(IntPtr profileHandle)
     {
         var info = new NVDRS_PROFILE { version = NvapiDrsWrapper.NVDRS_PROFILE_VER };
         var status = NvapiDrsWrapper.DRS_GetProfileInfo(Handle, profileHandle, ref info);
         if (status != NvAPI_Status.NVAPI_OK)
             throw new InvalidOperationException($"DRS_GetProfileInfo failed: {status}");
         return info;
     }

     /// <summary>
     /// Enumerates all applications associated with a profile.
     /// </summary>
     /// <param name="profileHandle">Handle to the profile.</param>
     /// <returns>List of executable filenames (e.g., "game.exe") - NOT full paths.</returns>
     public IReadOnlyList<string> EnumerateApplications(IntPtr profileHandle)
     {
         var result = new List<string>();
         var info = GetProfileInfo(profileHandle);  // Already exists, returns NVDRS_PROFILE

         if (info.numOfApps == 0)
             return result;

         var apps = new NVDRS_APPLICATION_V4[info.numOfApps];
         for (int i = 0; i < apps.Length; i++)
             apps[i].version = NvapiDrsWrapper.NVDRS_APPLICATION_VER;

         uint appCount = info.numOfApps;
         var status = NvapiDrsWrapper.DRS_EnumApplications(
             Handle, profileHandle, 0, ref appCount, ref apps);  // Use Handle, not _hSession

         if (status == NvAPI_Status.NVAPI_OK)
         {
             foreach (var app in apps)
             {
                 // appName contains the executable filename (e.g., "game.exe")
                 // NOT full path - NVAPI stores filename only in profile associations
                 if (!string.IsNullOrEmpty(app.appName))
                     result.Add(app.appName);
             }
         }
         return result;
     }
}
