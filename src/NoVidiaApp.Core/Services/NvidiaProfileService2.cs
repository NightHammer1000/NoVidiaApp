using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Native;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Async implementation of NVIDIA profile management using INvApiExecutor.
/// Uses NPI's direct NVAPI wrapper for driver settings operations.
/// </summary>
public sealed class NvidiaProfileService2(
    INvApiExecutor executor,
    ISettingsMetaService metaService,
    IProfilePersistenceService persistence,
    ILogger<NvidiaProfileService2> logger) : INvidiaProfileService
{
    private readonly INvApiExecutor _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    private readonly ISettingsMetaService _metaService = metaService ?? throw new ArgumentNullException(nameof(metaService));
    private readonly IProfilePersistenceService _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
    private readonly ILogger<NvidiaProfileService2> _logger = logger;
    private bool _disposed;

    public bool IsAvailable => _executor.IsAvailable;
    public string? DriverVersion => NvidiaDriverInfo.DriverVersion;

    public async Task<IReadOnlyList<ProfileSummary>> GetProfileSummariesAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return await _executor.EnqueueAsync(session =>
        {
            var globalProfile = session.GetGlobalProfile();
            var summaries = new List<ProfileSummary>();

            foreach (var profileHandle in session.EnumerateProfiles())
            {
                try
                {
                    var info = session.GetProfileInfo(profileHandle);
                    summaries.Add(new ProfileSummary
                    {
                        Name = info.profileName ?? "Unknown",
                        IsPredefined = info.isPredefined != 0,
                        IsGlobal = profileHandle == globalProfile
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogTrace(ex, "Skipping profile");
                }
            }

            return summaries;
        }, ct);
    }

    public async Task<ProfileSummary> GetGlobalProfileSummaryAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return await _executor.EnqueueAsync(session =>
        {
            var profileHandle = session.GetGlobalProfile();
            var info = session.GetProfileInfo(profileHandle);
            return new ProfileSummary
            {
                Name = info.profileName ?? "Base Profile",
                IsPredefined = info.isPredefined != 0,
                IsGlobal = true
            };
        }, ct);
    }

    public async Task<ProfileDetails?> GetProfileDetailsAsync(string profileName, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            return null;

         return await _executor.EnqueueAsync(session =>
         {
             var profileHandle = session.FindProfileByName(profileName);
             if (profileHandle is null)
                 return null;

             var globalProfile = session.GetGlobalProfile();
             var info = session.GetProfileInfo(profileHandle.Value);
             var isGlobal = profileHandle.Value == globalProfile;

             return new ProfileDetails
             {
                 Name = info.profileName ?? "Unknown",
                 IsPredefined = info.isPredefined != 0,
                 IsGlobal = isGlobal,
                 Applications = session.EnumerateApplications(profileHandle.Value),
                 Settings = GetSettings(session, profileHandle.Value)
             };
         }, ct);
    }

    public async Task<ProfileDetails> CreateProfileAsync(string profileName, string executablePath, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("Executable path cannot be empty", nameof(executablePath));

        // NVAPI stores the executable filename only, not the full path.
        var fileName = Path.GetFileName(executablePath);
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("Executable path does not contain a file name", nameof(executablePath));

        var details = await _executor.EnqueueAsync(session =>
        {
            if (session.FindProfileByName(profileName) is not null)
                throw new InvalidOperationException($"Profile '{profileName}' already exists");

            var handle = session.CreateProfile(profileName);
            session.CreateApplication(handle, fileName);

            return new ProfileDetails
            {
                Name = profileName,
                IsPredefined = false,
                IsGlobal = false,
                Applications = session.EnumerateApplications(handle),
                Settings = GetSettings(session, handle),
            };
        }, ct);

        await _executor.SaveAsync(ct);

        try
        {
            await _persistence.SnapshotAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Profile created but persistence snapshot failed");
        }

        _logger.LogInformation("Created profile '{Profile}' bound to '{File}'", profileName, fileName);
        return details;
    }

    public async Task<bool> DeleteProfileAsync(string profileName, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            return false;

        var deleted = await _executor.EnqueueAsync(session =>
        {
            var handle = session.FindProfileByName(profileName);
            if (handle is null) return false;

            var info = session.GetProfileInfo(handle.Value);
            if (info.isPredefined != 0)
                throw new InvalidOperationException($"Cannot delete predefined profile '{profileName}'");

            var global = session.GetGlobalProfile();
            if (handle.Value == global)
                throw new InvalidOperationException("Cannot delete the global profile");

            session.DeleteProfile(handle.Value);
            return true;
        }, ct);

        if (!deleted) return false;

        await _executor.SaveAsync(ct);

        try
        {
            await _persistence.SnapshotAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Profile deleted but persistence snapshot failed");
        }

        _logger.LogInformation("Deleted profile '{Profile}'", profileName);
        return true;
    }

    public async Task SetSettingAsync(string profileName, uint settingId, uint value, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

        await _executor.EnqueueAsync(session =>
        {
            var profileHandle = session.FindProfileByName(profileName)
                ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

            session.SetSetting(profileHandle, settingId, value);
        }, ct);
    }

    public async Task ResetSettingAsync(string profileName, uint settingId, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

        await _executor.EnqueueAsync(session =>
        {
            var profileHandle = session.FindProfileByName(profileName)
                ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

            session.DeleteSetting(profileHandle, settingId);
        }, ct);
    }

    public async Task RestoreProfileDefaultsAsync(string profileName, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty", nameof(profileName));

        await _executor.EnqueueAsync(session =>
        {
            var profileHandle = session.FindProfileByName(profileName)
                ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

            session.RestoreProfileDefaults(profileHandle);
        }, ct);
    }

    public async Task RestoreAllDefaultsAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _logger.LogWarning("Restoring all NVIDIA driver settings to factory defaults");

        await _executor.EnqueueAsync(session =>
        {
            session.RestoreAllDefaults();
        }, ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _executor.SaveAsync(ct);

        try
        {
            await _persistence.SnapshotAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Driver save succeeded but persistence snapshot failed");
        }
    }

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _executor.InvalidateAsync(ct);
    }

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
            var profileHandle = session.FindProfileByName(profileName)
                ?? throw new InvalidOperationException($"Profile '{profileName}' not found");

            var settingsData = new List<object>();
            foreach (var def in _metaService.AllSettings)
            {
                var value = session.GetSetting(profileHandle, def.Id);
                if (value.HasValue)
                {
                    settingsData.Add(new { Id = def.Id, Value = value.Value });
                }
            }

            var json = System.Text.Json.JsonSerializer.Serialize(settingsData, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(fullPath, json);
        }, ct);

        _logger.LogInformation("Created backup of profile {ProfileName} at {BackupPath}", profileName, fullPath);
        return fullPath;
    }

    private List<SettingState> GetSettings(NvApiSession session, IntPtr profileHandle)
    {
        var settings = new List<SettingState>();

        foreach (var settingDef in _metaService.AllSettings)
        {
            try
            {
                var value = session.GetSetting(profileHandle, settingDef.Id);
                settings.Add(new SettingState
                {
                    Definition = settingDef,
                    CurrentValue = value ?? settingDef.DefaultValue,
                    DefaultValue = settingDef.DefaultValue
                });
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Setting {SettingId:X8} unavailable", settingDef.Id);
            }
        }

        return settings;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }
}
