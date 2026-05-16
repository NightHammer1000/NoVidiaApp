using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Native;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// JSON-backed implementation of <see cref="IProfilePersistenceService"/>.
/// Stores per-profile setting overrides in %LOCALAPPDATA%/NoVidiaApp/profiles.json.
/// </summary>
public sealed class ProfilePersistenceService : IProfilePersistenceService
{
    private const int SchemaVersion = 1;

    private readonly INvApiExecutor _executor;
    private readonly ISettingsMetaService _metaService;
    private readonly ILogger<ProfilePersistenceService> _logger;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public string StorePath { get; }

    public ProfilePersistenceService(
        INvApiExecutor executor,
        ISettingsMetaService metaService,
        ILogger<ProfilePersistenceService> logger)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _metaService = metaService ?? throw new ArgumentNullException(nameof(metaService));
        _logger = logger;

        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NoVidiaApp");
        Directory.CreateDirectory(folder);
        StorePath = Path.Combine(folder, "profiles.json");
    }

    public async Task SnapshotAsync(CancellationToken ct = default)
    {
        if (!_executor.IsAvailable)
        {
            _logger.LogDebug("Skipping snapshot — NVAPI unavailable");
            return;
        }

        var curatedIds = _metaService.AllSettings
            .Select(s => s.Id)
            .ToHashSet();
        var defaults = _metaService.AllSettings
            .ToDictionary(s => s.Id, s => s.DefaultValue);

        var snapshot = await _executor.EnqueueAsync(session =>
        {
            var profiles = new List<PersistedProfile>();
            var global = session.GetGlobalProfile();

            foreach (var handle in session.EnumerateProfiles())
            {
                try
                {
                    var info = session.GetProfileInfo(handle);
                    var name = info.profileName;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    var settings = new Dictionary<string, uint>();
                    foreach (var id in curatedIds)
                    {
                        var value = session.GetSetting(handle, id);
                        if (value.HasValue && value.Value != defaults[id])
                        {
                            settings[$"0x{id:X8}"] = value.Value;
                        }
                    }

                    if (settings.Count == 0) continue;

                    profiles.Add(new PersistedProfile
                    {
                        Name = name,
                        IsGlobal = handle == global,
                        Applications = session.EnumerateApplications(handle).ToList(),
                        Settings = settings,
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Skipping profile during snapshot");
                }
            }

            return new PersistedStore
            {
                Version = SchemaVersion,
                SavedAt = DateTimeOffset.UtcNow,
                Profiles = profiles,
            };
        }, ct);

        await WriteAsync(snapshot, ct);
        _logger.LogInformation(
            "Persisted {ProfileCount} customized profile(s) to {Path}",
            snapshot.Profiles.Count, StorePath);
    }

    public async Task<int> ApplyAsync(CancellationToken ct = default)
    {
        if (!_executor.IsAvailable)
        {
            _logger.LogDebug("Skipping apply — NVAPI unavailable");
            return 0;
        }

        var store = await ReadAsync(ct);
        if (store is null || store.Profiles.Count == 0)
        {
            _logger.LogDebug("No persisted profiles to apply");
            return 0;
        }

        var curatedIds = _metaService.AllSettings
            .Select(s => s.Id)
            .ToHashSet();

        var applied = await _executor.EnqueueAsync(session =>
        {
            int writes = 0;
            int recreated = 0;
            int missingProfiles = 0;

            foreach (var profile in store.Profiles)
            {
                var handle = session.FindProfileByName(profile.Name);
                if (handle is null)
                {
                    if (profile.IsGlobal || profile.Applications.Count == 0)
                    {
                        // Global profile must always exist; if missing, something is very wrong.
                        // Game profiles with no app bindings cannot be sensibly recreated.
                        missingProfiles++;
                        _logger.LogWarning(
                            "Persisted profile '{Profile}' not found and cannot be recreated",
                            profile.Name);
                        continue;
                    }

                    try
                    {
                        var newHandle = session.CreateProfile(profile.Name);
                        foreach (var app in profile.Applications)
                        {
                            try
                            {
                                session.CreateApplication(newHandle, app);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex,
                                    "Failed to re-attach app '{App}' to recreated profile '{Profile}'",
                                    app, profile.Name);
                            }
                        }
                        handle = newHandle;
                        recreated++;
                        _logger.LogInformation(
                            "Recreated profile '{Profile}' with {AppCount} application binding(s)",
                            profile.Name, profile.Applications.Count);
                    }
                    catch (Exception ex)
                    {
                        missingProfiles++;
                        _logger.LogWarning(ex,
                            "Failed to recreate persisted profile '{Profile}' — skipping settings",
                            profile.Name);
                        continue;
                    }
                }

                foreach (var (key, value) in profile.Settings)
                {
                    if (!TryParseSettingId(key, out var id) || !curatedIds.Contains(id))
                        continue;

                    try
                    {
                        session.SetSetting(handle.Value, id, value);
                        writes++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex,
                            "Failed to restore setting {SettingId} on profile '{Profile}'",
                            key, profile.Name);
                    }
                }
            }

            return (writes, recreated, missingProfiles);
        }, ct);

        if (applied.writes > 0 || applied.recreated > 0)
        {
            await _executor.SaveAsync(ct);
        }

        _logger.LogInformation(
            "Restored {Writes} setting(s) across {Profiles} profile(s) ({Recreated} recreated, {Missing} missing)",
            applied.writes, store.Profiles.Count, applied.recreated, applied.missingProfiles);

        return applied.writes;
    }

    private async Task<PersistedStore?> ReadAsync(CancellationToken ct)
    {
        await _ioLock.WaitAsync(ct);
        try
        {
            if (!File.Exists(StorePath)) return null;
            await using var stream = File.OpenRead(StorePath);
            var store = await JsonSerializer.DeserializeAsync<PersistedStore>(stream, JsonOptions, ct);
            if (store is null) return null;
            if (store.Version != SchemaVersion)
            {
                _logger.LogWarning(
                    "Persisted profile store version {Found} differs from expected {Expected} — ignoring",
                    store.Version, SchemaVersion);
                return null;
            }
            return store;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read persisted profile store from {Path}", StorePath);
            return null;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private async Task WriteAsync(PersistedStore store, CancellationToken ct)
    {
        await _ioLock.WaitAsync(ct);
        try
        {
            var tempPath = StorePath + ".tmp";
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, store, JsonOptions, ct);
            }
            File.Move(tempPath, StorePath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write persisted profile store to {Path}", StorePath);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private static bool TryParseSettingId(string key, out uint id)
    {
        if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return uint.TryParse(key.AsSpan(2), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out id);
        return uint.TryParse(key, out id);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record PersistedStore
    {
        public int Version { get; init; }
        public DateTimeOffset SavedAt { get; init; }
        public List<PersistedProfile> Profiles { get; init; } = [];
    }

    private sealed record PersistedProfile
    {
        public required string Name { get; init; }
        public bool IsGlobal { get; init; }
        public List<string> Applications { get; init; } = [];
        public Dictionary<string, uint> Settings { get; init; } = [];
    }
}
