using NvAPIWrapper.DRS;
using NvAPIWrapper.DRS.SettingValues;
using NvAPIWrapper.Native.Exceptions;

namespace NoVidiaApp.Native;

/// <summary>
/// Manages NVAPI DRS sessions with safe lifecycle handling.
/// Wraps NvAPIWrapper.Net's <see cref="DriverSettingsSession"/> for simplified usage.
/// </summary>
/// <remarks>
/// <para>
/// <b>Thread-safety:</b> This type is NOT thread-safe. It is intended to be used within
/// a single thread, such as the serialized worker thread in <see cref="NvApiExecutor"/>.
/// </para>
/// <para>
/// The manager handles lazy initialization of the session and ensures proper disposal
/// of native resources when the session is closed or the manager is disposed.
/// </para>
/// </remarks>
public sealed class NvApiSessionManager : IDisposable
{
    /// <summary>
    /// Cached session instance created lazily on first access.
    /// </summary>
    private DriverSettingsSession? _session;
    /// <summary>
    /// Tracks whether this manager has been disposed.
    /// </summary>
    private bool _disposed;


    /// <summary>
    /// Gets the underlying <see cref="DriverSettingsSession"/>. Creates and loads one if not already open.
    /// </summary>
    /// <value>
    /// The current driver settings session.
    /// </value>
    /// <exception cref="ObjectDisposedException">Thrown if the manager has been disposed.</exception>
    /// <exception cref="NVIDIAApiException">Thrown if the session fails to initialize or load.</exception>
    public DriverSettingsSession Session
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_session is null)
            {
                _session = DriverSettingsSession.CreateAndLoad();
            }
            return _session;
        }
    }

    /// <summary>
    /// Gets a value indicating whether a session is currently open and active.
    /// </summary>
    public bool IsSessionOpen => _session is not null && !_disposed;

    /// <summary>
    /// Gets the global profile that applies to all applications by default.
    /// </summary>
    /// <value>
    /// The "Base Profile" in NVIDIA terms, which contains global driver settings.
    /// </value>
    public DriverSettingsProfile GlobalProfile => Session.CurrentGlobalProfile;

    /// <summary>
    /// Gets the base profile containing NVIDIA's hardcoded default settings.
    /// </summary>
    public DriverSettingsProfile BaseProfile => Session.BaseProfile;

    /// <summary>
    /// Gets all registered profiles in the current driver database.
    /// </summary>
    public IEnumerable<DriverSettingsProfile> AllProfiles => Session.Profiles;

    /// <summary>
    /// Gets the total number of registered profiles in the driver database.
    /// </summary>
    public int ProfileCount => Session.NumberOfProfiles;

    /// <summary>
    /// Finds a profile by its unique name.
    /// </summary>
    /// <param name="profileName">The case-sensitive name of the profile to find.</param>
    /// <returns>
    /// The <see cref="DriverSettingsProfile"/> if found; otherwise, <c>null</c>.
    /// </returns>
    /// <remarks>
    /// Profile names are case-sensitive and can be up to 2048 characters long.
    /// </remarks>
    public DriverSettingsProfile? FindProfile(string profileName)
    {
        try
        {
            return Session.FindProfileByName(profileName);
        }
        catch (NVIDIAApiException)
        {
            return null;
        }
    }

    /// <summary>
    /// Finds the profile associated with a specific application executable.
    /// </summary>
    /// <param name="executableName">The name of the executable (e.g., "game.exe" or full path).</param>
    /// <returns>
    /// The <see cref="DriverSettingsProfile"/> associated with the application if found; otherwise, <c>null</c>.
    /// </returns>
    public DriverSettingsProfile? FindApplicationProfile(string executableName)
    {
        try
        {
            return Session.FindApplicationProfile(executableName);
        }
        catch (NVIDIAApiException)
        {
            return null;
        }
    }

    /// <summary>
    /// Creates a new profile with the specified name in the current session.
    /// </summary>
    /// <param name="profileName">The name for the new profile.</param>
    /// <returns>
    /// The newly created <see cref="DriverSettingsProfile"/>.
    /// </returns>
    /// <exception cref="NVIDIAApiException">Thrown if the profile creation fails (e.g., name already exists).</exception>
    /// <remarks>
    /// The profile is created in memory; call <see cref="Save"/> to persist it to the driver.
    /// </remarks>
    public DriverSettingsProfile CreateProfile(string profileName)
    {
        return DriverSettingsProfile.CreateProfile(Session, profileName);
    }

    /// <summary>
    /// Persists all pending changes in the current session to the NVIDIA driver database.
    /// </summary>
    /// <exception cref="NVIDIAApiException">Thrown if the save operation fails.</exception>
    public void Save()
    {
        Session.Save();
    }

    /// <summary>
    /// Exports the current driver settings to a file.
    /// </summary>
    /// <param name="filePath">The full path where the settings file should be saved.</param>
    /// <exception cref="NVIDIAApiException">Thrown if the export fails.</exception>
    public void SaveToFile(string filePath)
    {
        Session.Save(filePath);
    }

    /// <summary>
    /// Restores all driver profiles and settings to their factory default values.
    /// </summary>
    /// <exception cref="NVIDIAApiException">Thrown if the restoration fails.</exception>
    /// <remarks>
    /// This is a destructive operation that affects all profiles. Use with caution.
    /// </remarks>
    public void RestoreAllDefaults()
    {
        Session.RestoreDefaults();
    }

    /// <summary>
    /// Closes the current session and releases underlying native resources.
    /// A new session will be created automatically on the next access to <see cref="Session"/>.
    /// </summary>
    public void CloseSession()
    {
        if (_session is not null)
        {
            _session.Dispose();
            _session = null;
        }
    }

    /// <summary>
    /// Disposes the manager, closes the active session, and releases all resources.
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            CloseSession();
            _disposed = true;
        }
    }

}
