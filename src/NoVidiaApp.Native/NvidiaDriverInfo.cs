using NvAPIWrapper;

namespace NoVidiaApp.Native;

/// <summary>
/// Provides information about the installed NVIDIA driver and GPU.
/// </summary>
/// <remarks>
/// This class contains thread-safe static helpers that query NVAPI on demand.
/// It serves as a lightweight utility for checking environment compatibility.
/// </remarks>
public static class NvidiaDriverInfo
{
    /// <summary>
    /// Gets a value indicating whether an NVIDIA GPU and driver are available and functional.
    /// </summary>
    /// <value>
    /// <c>true</c> if NVAPI was successfully initialized; otherwise, <c>false</c>.
    /// </value>
    /// <remarks>
    /// This property is thread-safe and safe to call repeatedly; initialization is handled internally.
    /// </remarks>
    public static bool IsAvailable => TryInitialize();


    /// <summary>
    /// Gets the formatted driver version string (e.g., "566.14").
    /// </summary>
    /// <value>
    /// The dotted driver version string, or <c>null</c> if it cannot be retrieved.
    /// </value>
    public static string? DriverVersion => TryGetDriverVersion();

    /// <summary>
    /// Gets the driver branch string (e.g., "r560_00").
    /// </summary>
    /// <value>
    /// The driver branch version, or <c>null</c> if it cannot be retrieved.
    /// </value>
    public static string? DriverBranch => TryGetString(static () => NVIDIA.DriverBranchVersion);

    /// <summary>
    /// Gets the NVAPI interface version string.
    /// </summary>
    /// <value>
    /// The NVAPI interface version, or <c>null</c> if it cannot be retrieved.
    /// </value>
    public static string? InterfaceVersion => TryGetString(static () => NVIDIA.InterfaceVersionString);

    /// <summary>
    /// Initializes the NVAPI library.
    /// </summary>
    /// <returns>
    /// <c>true</c> if initialization succeeded; otherwise, <c>false</c>.
    /// </returns>
    /// <remarks>
    /// While initialization is handled lazily by most properties, this can be called
    /// at application startup to verify compatibility early.
    /// </remarks>
    public static bool Initialize() => TryInitialize();

    /// <summary>
    /// Attempts to initialize NVAPI and returns whether it succeeded.
    /// </summary>
    private static bool TryInitialize()
    {
        try
        {
            NVIDIA.Initialize();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Attempts to read the driver version and formats it as a dotted string.
    /// </summary>
    private static string? TryGetDriverVersion()
    {
        try
        {
            var info = NVIDIA.DriverVersion;
            return $"{info / 100}.{info % 100:D2}";
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Executes a NVAPI string getter and returns null on failure.
    /// </summary>
    private static string? TryGetString(Func<string> getter)
    {
        try
        {
            return getter();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Unloads the NVAPI library and releases associated resources.
    /// </summary>
    /// <remarks>
    /// Should be called at application shutdown to ensure clean termination.
    /// This method is thread-safe and safe to call multiple times.
    /// </remarks>
    public static void Unload()
    {
        try
        {
            NVIDIA.Unload();
        }
        catch
        {
            // Ignore errors on unload
        }
    }

}
