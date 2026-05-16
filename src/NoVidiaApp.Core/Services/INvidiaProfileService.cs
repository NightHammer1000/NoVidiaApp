using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for managing NVIDIA driver profiles and settings.
/// </summary>
/// <remarks>
/// All operations are asynchronous and thread-safe. Calls are serialized via the 
/// <c>INvApiExecutor</c> to meet NVIDIA driver API threading requirements.
/// </remarks>
public interface INvidiaProfileService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether the NVIDIA driver and NVAPI are available on the current system.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Gets the current NVIDIA driver version string (e.g., "551.23").
    /// </summary>
    string? DriverVersion { get; }

    /// <summary>
    /// Retrieves lightweight summaries of all profiles for fast list display.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of profile summaries.</returns>
    /// <remarks>This method only loads names and basic metadata, not settings or applications.</remarks>
    Task<IReadOnlyList<ProfileSummary>> GetProfileSummariesAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves the summary for the global (Base) profile.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the global profile summary.</returns>
    Task<ProfileSummary> GetGlobalProfileSummaryAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves full details for a specific profile, including all its settings and associated applications.
    /// </summary>
    /// <param name="profileName">The case-sensitive name of the profile to load.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the full profile details, or <see langword="null"/> if the profile was not found.</returns>
    Task<ProfileDetails?> GetProfileDetailsAsync(string profileName, CancellationToken ct = default);

    /// <summary>
    /// Creates a new custom game profile and associates it with a specific executable.
    /// </summary>
    /// <param name="profileName">The unique name for the new profile.</param>
    /// <param name="executablePath">The full path to the game executable file.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the details of the newly created profile.</returns>
    Task<ProfileDetails> CreateProfileAsync(string profileName, string executablePath, CancellationToken ct = default);

    /// <summary>
    /// Deletes an existing custom profile by name.
    /// </summary>
    /// <param name="profileName">The name of the profile to delete.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result is <see langword="true"/> if the profile was successfully deleted; otherwise, <see langword="false"/>.</returns>
    /// <remarks>Global and predefined driver profiles cannot be deleted.</remarks>
    Task<bool> DeleteProfileAsync(string profileName, CancellationToken ct = default);

    /// <summary>
    /// Modifies a specific setting value within a profile.
    /// </summary>
    /// <param name="profileName">The name of the profile to modify.</param>
    /// <param name="settingId">The NVAPI-specific ID of the setting.</param>
    /// <param name="value">The new value to assign to the setting.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Changes are held in memory and not persisted to the driver database until <see cref="SaveChangesAsync"/> is called.
    /// </remarks>
    Task SetSettingAsync(string profileName, uint settingId, uint value, CancellationToken ct = default);

    /// <summary>
    /// Resets a specific setting to its driver-default value within a profile.
    /// </summary>
    /// <param name="profileName">The name of the profile to modify.</param>
    /// <param name="settingId">The NVAPI-specific ID of the setting.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Changes are not persisted to the driver until <see cref="SaveChangesAsync"/> is called.
    /// </remarks>
    Task ResetSettingAsync(string profileName, uint settingId, CancellationToken ct = default);

    /// <summary>
    /// Restores all settings in a profile to their factory default values.
    /// </summary>
    /// <param name="profileName">The name of the profile to restore.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// This removes all user-made modifications for the profile. Changes are persisted after calling <see cref="SaveChangesAsync"/>.
    /// </remarks>
    Task RestoreProfileDefaultsAsync(string profileName, CancellationToken ct = default);

    /// <summary>
    /// Restores all profiles and settings to NVIDIA factory defaults.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// This is a destructive operation that removes all user-made modifications across all profiles.
    /// Changes are persisted after calling <see cref="SaveChangesAsync"/>.
    /// </remarks>
    Task RestoreAllDefaultsAsync(CancellationToken ct = default);

    /// <summary>
    /// Persists all pending changes to the NVIDIA driver database.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    /// Invalidates the current driver session and reloads all data.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>Use this to synchronize the app state with external changes made via other tools.</remarks>
    Task RefreshAsync(CancellationToken ct = default);

    /// <summary>
    /// Creates a backup file of the specified profile.
    /// </summary>
    /// <param name="profileName">The name of the profile to backup.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the full path to the generated backup file.</returns>
    Task<string> CreateBackupAsync(string profileName, CancellationToken ct = default);
}
