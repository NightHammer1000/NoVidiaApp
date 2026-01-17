using System.Runtime.Versioning;
using Microsoft.Win32;

using Microsoft.Extensions.Logging;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Manages the DLSS on-screen indicator via the NGXCore registry key.
/// Registry path: HKEY_LOCAL_MACHINE\SOFTWARE\NVIDIA Corporation\Global\NGXCore
/// Value: ShowDlssIndicator (DWORD)
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DlssIndicatorService : IDlssIndicatorService
{
    /// <summary>
    /// Registry path containing the NGXCore configuration values.
    /// </summary>
    private const string NgxCoreRegistryPath = @"SOFTWARE\NVIDIA Corporation\Global\NGXCore";

    /// <summary>
    /// Registry value name controlling the DLSS indicator display.
    /// </summary>
    private const string ShowDlssIndicatorValue = "ShowDlssIndicator";

    /// <summary>
    /// Registry value representing a disabled DLSS indicator.
    /// </summary>
    private const int IndicatorDisabled = 0;

    /// <summary>
    /// Registry value enabling the indicator for all DLSS DLLs.
    /// </summary>
    private const int IndicatorEnabledForAllDlls = 1024;

    /// <summary>
    /// Logger for registry and indicator state operations.
    /// </summary>
    private readonly ILogger<DlssIndicatorService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DlssIndicatorService"/> class.
    /// </summary>
    /// <param name="logger">Logger instance for diagnostics.</param>
    public DlssIndicatorService(ILogger<DlssIndicatorService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Gets a value indicating whether the DLSS on-screen indicator is enabled.
    /// </summary>
    public bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(NgxCoreRegistryPath);
                if (key?.GetValue(ShowDlssIndicatorValue) is int value)
                {
                    return value > IndicatorDisabled;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read DLSS indicator state.");
                return false;
            }
        }
    }

    /// <summary>
    /// Enables the DLSS on-screen indicator via the registry.
    /// </summary>
    /// <returns><c>true</c> when the registry update succeeds; otherwise <c>false</c>.</returns>
    public bool Enable()
    {
        try
        {
            using var key = Registry.LocalMachine.CreateSubKey(NgxCoreRegistryPath);
            key?.SetValue(ShowDlssIndicatorValue, IndicatorEnabledForAllDlls, RegistryValueKind.DWord);
            _logger.LogInformation("Enabled DLSS Indicator (Set {Value} at {Path})", IndicatorEnabledForAllDlls, NgxCoreRegistryPath);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enable DLSS indicator.");
            return false;
        }
    }

    /// <summary>
    /// Disables the DLSS on-screen indicator via the registry.
    /// </summary>
    /// <returns><c>true</c> when the registry update succeeds; otherwise <c>false</c>.</returns>
    public bool Disable()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(NgxCoreRegistryPath, writable: true);
            key?.DeleteValue(ShowDlssIndicatorValue, throwOnMissingValue: false);
            _logger.LogInformation("Disabled DLSS Indicator (Removed value from {Path})", NgxCoreRegistryPath);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to disable DLSS indicator.");
            return false;
        }
    }
}
