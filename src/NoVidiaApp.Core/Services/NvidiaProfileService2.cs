using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Native;
using NvAPIWrapper.DRS;
using NvAPIWrapper.Native.Exceptions;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Async implementation of NVIDIA profile management using INvApiExecutor.
/// All NvAPI calls are serialized through the executor for thread safety.
/// </summary>
public sealed class NvidiaProfileService2(
    INvApiExecutor executor,
    ISettingsMetaService metaService,
    ILogger<NvidiaProfileService2> logger) : INvidiaProfileService
{
    private readonly INvApiExecutor _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    private readonly ISettingsMetaService _metaService = metaService ?? throw new ArgumentNullException(nameof(metaService));
    private readonly ILogger<NvidiaProfileService2> _logger = logger;
    private bool _disposed;

    /// <summary>
    /// Gets a value indicating whether the NVIDIA driver API is available on the current system.
    /// </summary>
    public bool IsAvailable => _executor.IsAvailable;

    /// <summary>
    /// Gets the current NVIDIA driver version string (e.g., "566.14").
    /// </summary>
    public string? DriverVersion => NvidiaDriverInfo.DriverVersion;

/// <inheritdoc />
/// <summary>
/// Retrieves lightweight summaries of all driver profiles.
/// </summary>
public async Task<IReadOnlyList<ProfileSummary>> GetProfileSummariesAsync(CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    return await _executor.EnqueueAsync(session =>
    {
        var globalProfile = session.CurrentGlobalProfile;
        List<ProfileSummary> summaries = new();

        foreach (var profile in session.Profiles)
        {
            if (TryCreateProfileSummary(profile, globalProfile, out var summary))
            {
                summaries.Add(summary);
            }
        }

        return summaries;
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Retrieves the summary for the global driver profile.
/// </summary>
public async Task<ProfileSummary> GetGlobalProfileSummaryAsync(CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    return await _executor.EnqueueAsync(session =>
    {
        var profile = session.CurrentGlobalProfile;
        return CreateProfileSummary(profile, true, "Base Profile");
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Loads full details for a specific profile, including all settings and applications.
/// </summary>
public async Task<ProfileDetails?> GetProfileDetailsAsync(string profileName, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        return null;

    return await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName);
        if (profile is null)
            return null;

        return ConvertToProfileDetails(session, profile);
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Creates a new driver profile and associates it with an executable.
/// </summary>
public async Task<ProfileDetails> CreateProfileAsync(string profileName, string executablePath, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

    if (profileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        throw new ArgumentException("Profile name contains invalid characters", nameof(profileName));

    if (string.IsNullOrWhiteSpace(executablePath))
        throw new ArgumentException("Executable path cannot be empty", nameof(executablePath));

    if (!executablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("Executable path must end with .exe", nameof(executablePath));

    return await _executor.EnqueueAsync(session =>
    {
        // Create the profile
        var profile = DriverSettingsProfile.CreateProfile(session, profileName);

        // Add the executable as an application
        var appName = Path.GetFileName(executablePath);
        ProfileApplication.CreateApplication(profile, appName);

        return ConvertToProfileDetails(session, profile);
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Deletes an existing driver profile.
/// </summary>
public async Task<bool> DeleteProfileAsync(string profileName, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        return false;

    return await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName);
        if (profile is null)
            return false;

        profile.Delete();
        return true;
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Updates a numeric setting value in the specified profile.
/// </summary>
public async Task SetSettingAsync(string profileName, uint settingId, uint value, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

    await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName)
            ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

        profile.SetSetting(settingId, value);
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Resets a specific setting to its driver default value.
/// </summary>
public async Task ResetSettingAsync(string profileName, uint settingId, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

    await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName)
            ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

        profile.DeleteSetting(settingId);
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Removes all user modifications from a profile, reverting it to clean driver state.
/// </summary>
public async Task RestoreProfileDefaultsAsync(string profileName, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

    await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName)
            ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

        // RestoreDefaults removes all user modifications from the profile
        profile.RestoreDefaults();
    }, ct);
}

/// <inheritdoc />
/// <summary>
/// Commits all pending profile and setting changes to the NVIDIA driver database.
/// </summary>
public async Task SaveChangesAsync(CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);
    await _executor.SaveAsync(ct);
}

/// <inheritdoc />
/// <summary>
/// Invalidates the current native session and reloads settings from the driver.
/// </summary>
public async Task RefreshAsync(CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);
    await _executor.InvalidateAsync(ct);
}

/// <inheritdoc />
/// <summary>
/// Exports the current settings of a profile to a JSON backup file.
/// </summary>
public async Task<string> CreateBackupAsync(string profileName, CancellationToken ct = default)
{
    ObjectDisposedException.ThrowIf(_disposed, this);

    if (string.IsNullOrWhiteSpace(profileName))
        throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

    var backupDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NoVidiaApp", "Backups");
    Directory.CreateDirectory(backupDir);

    var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
    var safeName = string.Join("_", profileName.Split(Path.GetInvalidFileNameChars()));
    var fileName = $"{safeName}_{timestamp}.json";
    var fullPath = Path.Combine(backupDir, fileName);

    await _executor.EnqueueAsync(session =>
    {
        var profile = FindProfileByName(session, profileName)
            ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

        var settingsData = profile.Settings
            .Select(s => new
            {
                Id = s.SettingId,
                Value = s.CurrentValue
            })
            .ToList();

        var json = System.Text.Json.JsonSerializer.Serialize(settingsData, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(fullPath, json);
    }, ct);

    _logger.LogInformation("Created backup of profile {ProfileName} at {BackupPath}", profileName, fullPath);
    return fullPath;
}

/// <summary>
/// Finds a profile by name in the session.
/// </summary>
/// <param name="session">The current driver settings session.</param>
/// <param name="profileName">The profile name to locate.</param>
/// <returns>The matching profile, or null if not found.</returns>
private DriverSettingsProfile? FindProfileByName(DriverSettingsSession session, string profileName)
{
    try
    {
        foreach (var profile in session.Profiles)
        {
            if (string.Equals(profile.Name, profileName, StringComparison.Ordinal))
            {
                return profile;
            }
        }

        return null;
    }
    catch (NVIDIAApiException ex)
    {
        _logger.LogError(ex, "Failed to enumerate profiles");
        return null;
    }
}

/// <summary>
/// Converts a driver profile to a populated <see cref="ProfileDetails"/> instance.
/// </summary>
/// <param name="session">The active driver settings session.</param>
/// <param name="profile">The profile to convert.</param>
/// <returns>The detailed profile model.</returns>
private ProfileDetails ConvertToProfileDetails(DriverSettingsSession session, DriverSettingsProfile profile)
{
    var isGlobal = profile == session.CurrentGlobalProfile;

    return new ProfileDetails
    {
        Name = profile.Name ?? "Unknown",
        IsPredefined = profile.IsPredefined,
        IsGlobal = isGlobal,
        Applications = GetApplications(profile, isGlobal),
        Settings = GetSettings(profile)
    };
}

/// <summary>
/// Retrieves application names associated with a profile.
/// </summary>
/// <param name="profile">The driver profile to inspect.</param>
/// <param name="isGlobal">Whether the profile is the global profile.</param>
/// <returns>The list of application names.</returns>
private List<string> GetApplications(DriverSettingsProfile profile, bool isGlobal)
{
    if (isGlobal)
    {
        return new List<string>();
    }

    List<string> apps = new();
    try
    {
        foreach (var app in profile.Applications)
        {
            apps.Add(app.ApplicationName);
        }
    }
    catch (NVIDIAApiException ex)
    {
        _logger.LogWarning(ex, "Failed to read applications");
    }

    return apps;
}

/// <summary>
/// Builds setting state entries for the curated settings list.
/// </summary>
/// <param name="profile">The driver profile to read settings from.</param>
/// <returns>The list of resolved setting states.</returns>
private List<SettingState> GetSettings(DriverSettingsProfile profile)
{
    List<SettingState> settings = new();

    foreach (var settingDef in _metaService.AllSettings)
    {
        var settingState = TryCreateSettingState(profile, settingDef);
        if (settingState is not null)
        {
            settings.Add(settingState);
        }
    }

    return settings;
}

/// <summary>
/// Attempts to build a setting state for the supplied definition.
/// </summary>
/// <param name="profile">The driver profile to read from.</param>
/// <param name="definition">The curated setting definition.</param>
/// <returns>The populated setting state, or null if unavailable.</returns>
private SettingState? TryCreateSettingState(DriverSettingsProfile profile, SettingDefinition definition)
{
    try
    {
        var setting = profile.GetSetting(definition.Id);
        if (setting is null)
        {
            return CreateDefaultSettingState(definition);
        }

        var currentValue = ConvertSettingValue(setting.CurrentValue);
        var defaultValue = GetDefaultSettingValue(setting, currentValue);

        return new SettingState
        {
            Definition = definition,
            CurrentValue = currentValue,
            DefaultValue = defaultValue
        };
    }
    catch (NVIDIAApiException ex)
    {
        // Log at debug level as this can happen for many unsupported settings
        _logger.LogDebug(ex, "Setting {SettingId:X8} unavailable", definition.Id);
        return null;
    }
}

/// <summary>
/// Creates a setting state that uses the definition's default values.
/// </summary>
/// <param name="definition">The curated setting definition.</param>
/// <returns>A default setting state instance.</returns>
private static SettingState CreateDefaultSettingState(SettingDefinition definition)
{
    return new SettingState
    {
        Definition = definition,
        CurrentValue = definition.DefaultValue,
        DefaultValue = definition.DefaultValue
    };
}

/// <summary>
/// Resolves the default value for a profile setting when available.
/// </summary>
/// <param name="setting">The driver setting instance.</param>
/// <param name="currentValue">The current value fallback.</param>
/// <returns>The resolved default value.</returns>
private uint GetDefaultSettingValue(ProfileSetting setting, uint currentValue)
{
    if (!setting.IsPredefinedValueValid)
    {
        return currentValue;
    }

    try
    {
        return ConvertSettingValue(setting.PredefinedValue);
    }
    catch (NVIDIAApiException ex)
    {
        _logger.LogWarning(ex, "Failed to read default setting");
        return currentValue;
    }
}

/// <summary>
/// Converts a setting value from object to uint.
/// NvAPIWrapper returns object type for setting values.
/// </summary>
/// <param name="value">The raw setting value.</param>
/// <returns>The converted unsigned integer value.</returns>
private static uint ConvertSettingValue(object? value)
{
    return value switch
    {
        uint u => u,
        int i => (uint)i,
        Enum e => Convert.ToUInt32(e),
        _ => 0
    };
}

/// <summary>
/// Marks the service as disposed to prevent further use.
/// </summary>
public void Dispose()
{
    if (_disposed)
    {
        return;
    }

    // Note: We don't dispose the executor here as it's a shared singleton
    _disposed = true;
}

/// <summary>
/// Attempts to create a profile summary while handling driver API failures.
/// </summary>
/// <param name="profile">The profile to summarize.</param>
/// <param name="globalProfile">The global profile instance.</param>
/// <param name="summary">The created summary output.</param>
/// <returns>True when the summary was created successfully; otherwise, false.</returns>
private bool TryCreateProfileSummary(
    DriverSettingsProfile profile,
    DriverSettingsProfile globalProfile,
    out ProfileSummary summary)
{
    try
    {
        summary = CreateProfileSummary(profile, profile == globalProfile, "Unknown");
        return true;
    }
    catch (NVIDIAApiException ex)
    {
        _logger.LogTrace(ex, "Skipping profile summary");
        summary = default!;
        return false;
    }
}

/// <summary>
/// Creates a profile summary model from a driver profile.
/// </summary>
/// <param name="profile">The driver profile.</param>
/// <param name="isGlobal">Whether the profile is global.</param>
/// <param name="fallbackName">Fallback name when the profile name is unavailable.</param>
/// <returns>The profile summary model.</returns>
private static ProfileSummary CreateProfileSummary(
    DriverSettingsProfile profile,
    bool isGlobal,
    string fallbackName)
{
    return new ProfileSummary
    {
        Name = profile.Name ?? fallbackName,
        IsPredefined = profile.IsPredefined,
        IsGlobal = isGlobal
    };
}
}
