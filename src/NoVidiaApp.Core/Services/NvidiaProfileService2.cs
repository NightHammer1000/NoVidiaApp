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
    ILogger<NvidiaProfileService2> logger) : INvidiaProfileService
{
    private readonly INvApiExecutor _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    private readonly ISettingsMetaService _metaService = metaService ?? throw new ArgumentNullException(nameof(metaService));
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

        // TODO: Implement profile creation using NvapiDrsWrapper.DRS_CreateProfile
        throw new NotImplementedException("Profile creation not yet implemented");
    }

    public async Task<bool> DeleteProfileAsync(string profileName, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(profileName))
            return false;

        // TODO: Implement profile deletion using NvapiDrsWrapper.DRS_DeleteProfile
        throw new NotImplementedException("Profile deletion not yet implemented");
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
