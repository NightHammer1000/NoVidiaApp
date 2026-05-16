namespace NoVidiaApp.Core.Services;

/// <summary>
/// Persists modified driver-profile settings to disk and re-applies them on startup so
/// user customizations survive driver re-installs and clean wipes.
/// </summary>
public interface IProfilePersistenceService
{
    /// <summary>
    /// Captures every profile's modified (non-default) curated settings into the on-disk store.
    /// </summary>
    Task SnapshotAsync(CancellationToken ct = default);

    /// <summary>
    /// Re-applies persisted settings to matching driver profiles, then saves to the driver DB.
    /// Returns the number of settings successfully written.
    /// </summary>
    Task<int> ApplyAsync(CancellationToken ct = default);

    /// <summary>
    /// Full path to the JSON file used for persistence.
    /// </summary>
    string StorePath { get; }
}
