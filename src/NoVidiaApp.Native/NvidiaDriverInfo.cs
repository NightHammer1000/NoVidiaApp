using System.Text;

namespace NoVidiaApp.Native;

/// <summary>
/// Provides information about the installed NVIDIA driver and GPU.
/// </summary>
public static class NvidiaDriverInfo
{
    private static bool? _isAvailable;
    private static string? _driverVersion;
    private static string? _driverBranch;

    /// <summary>
    /// Gets a value indicating whether an NVIDIA GPU and driver are available.
    /// </summary>
    public static bool IsAvailable
    {
        get
        {
            if (_isAvailable.HasValue)
                return _isAvailable.Value;

            _isAvailable = TryInitialize();
            return _isAvailable.Value;
        }
    }

    /// <summary>
    /// Gets the formatted driver version string (e.g., "566.14").
    /// </summary>
    public static string? DriverVersion
    {
        get
        {
            if (_driverVersion != null)
                return _driverVersion;

            if (!IsAvailable)
                return null;

            TryGetDriverInfo();
            return _driverVersion;
        }
    }

    /// <summary>
    /// Gets the driver branch string (e.g., "r560_00").
    /// </summary>
    public static string? DriverBranch
    {
        get
        {
            if (_driverBranch != null)
                return _driverBranch;

            if (!IsAvailable)
                return null;

            TryGetDriverInfo();
            return _driverBranch;
        }
    }

    public static bool Initialize() => IsAvailable;

    private static bool TryInitialize()
    {
        try
        {
            var status = NvapiDrsWrapper.NvAPI_Initialize?.Invoke();
            return status == NvAPI_Status.NVAPI_OK;
        }
        catch
        {
            return false;
        }
    }

    private static void TryGetDriverInfo()
    {
        try
        {
            uint driverVersion = 0;
            var branchString = new StringBuilder(64);
            var status = NvapiDrsWrapper.SYS_GetDriverAndBranchVersion?.Invoke(ref driverVersion, branchString);

            if (status == NvAPI_Status.NVAPI_OK)
            {
                _driverVersion = $"{driverVersion / 100}.{driverVersion % 100:D2}";
                _driverBranch = branchString.ToString();
            }
        }
        catch
        {
            // Ignore errors
        }
    }

    public static void Unload()
    {
        try
        {
            NvapiDrsWrapper.Unload?.Invoke();
        }
        catch
        {
            // Ignore errors on unload
        }
    }
}
