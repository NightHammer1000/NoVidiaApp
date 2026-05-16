namespace NoVidiaApp.Core.Models;

/// <summary>
/// Represents a setting value within a profile.
/// Named SettingState to avoid collision with NvAPIWrapper.DRS.ProfileSetting.
/// </summary>
public sealed record SettingState
{
    /// <summary>
    /// The setting definition with metadata.
    /// </summary>
    public required SettingDefinition Definition { get; init; }

    /// <summary>
    /// The current value of this setting.
    /// </summary>
    public uint CurrentValue { get; init; }

    /// <summary>
    /// The default value for this setting.
    /// </summary>
    public uint DefaultValue { get; init; }

    /// <summary>
    /// Whether this setting has been modified from default.
    /// </summary>
    public bool IsModified => CurrentValue != DefaultValue;

    /// <summary>
    /// Gets the display name of the current value.
    /// </summary>
    public string CurrentValueName =>
        Definition.Values.FirstOrDefault(v => v.Value == CurrentValue)?.Name
        ?? $"0x{CurrentValue:X8}";
}
