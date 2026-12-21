using System.Text.Json;
using FControl.Models;

namespace FControl.Services;

public sealed class AppConfigurationService
{
    private const int MaxRecentScriptRuns = 20;

    public AppConfigurationService()
    {
        ConfigPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FControl",
            "settings.json");

        Current = LoadConfiguration();
        Save();
    }

    public event EventHandler? ConfigurationChanged;

    public string ConfigPath { get; }
    public AppConfiguration Current { get; private set; }

    public void SetKeyMappings(IEnumerable<KeyMappingConfig> mappings)
    {
        Current.KeyMappings = mappings.Select(static mapping => mapping.Clone()).ToList();
        Current = Normalize(Current);
        Save();
    }

    public void SetCustomHotkeys(IEnumerable<CustomHotkeyConfig> hotkeys)
    {
        Current.CustomHotkeys = hotkeys.Select(static hotkey => hotkey.Clone()).ToList();
        Current = Normalize(Current);
        Save();
    }

    public void SetRuntimePaths(RuntimePathConfig runtimePaths)
    {
        Current.RuntimePaths = runtimePaths.Clone();
        Current = Normalize(Current);
        Save();
    }

    public void AcceptScriptSafetyWarning()
    {
        Current.ScriptSafetyWarningAccepted = true;
        Current = Normalize(Current);
        Save();
    }

    public void AddScriptRunResult(ScriptRunResult result)
    {
        Current.RecentScriptRuns.Insert(0, result.Clone());
        if (Current.RecentScriptRuns.Count > MaxRecentScriptRuns)
        {
            Current.RecentScriptRuns.RemoveRange(MaxRecentScriptRuns, Current.RecentScriptRuns.Count - MaxRecentScriptRuns);
        }

        Save();
    }

    public void ClearScriptRunResults()
    {
        Current.RecentScriptRuns.Clear();
        Save();
    }

    public void SetControlSteps(int brightnessStepPercent, int volumeStepPercent)
    {
        Current.BrightnessStepPercent = brightnessStepPercent;
        Current.VolumeStepPercent = volumeStepPercent;
        Current = Normalize(Current);
        Save();
    }

    public void SetOverlaySettings(double durationSeconds, double volumeDurationSeconds, int opacityPercent)
    {
        Current.OverlayDurationSeconds = durationSeconds;
        Current.VolumeOverlayDurationSeconds = volumeDurationSeconds;
        Current.OverlayOpacityPercent = opacityPercent;
        Current = Normalize(Current);
        Save();
    }

    public void SetDesktopKeyMappingEnabled(bool enabled)
    {
        Current.DesktopKeyMappingEnabled = enabled;
        Current = Normalize(Current);
        Save();
    }

    public void SetDesktopKeyMappingDisplayConfig(DesktopKeyMappingDisplayConfig displayConfig)
    {
        Current.DesktopKeyMapping = displayConfig.Clone();
        Current = Normalize(Current);
        Save();
    }

    public void SetAdvancedSettings(
        bool compatibilityModeEnabled,
        bool startupEnabled,
        bool coldStartEnabled,
        bool keepTrayIconEnabled,
        bool backgroundPerformanceModeEnabled,
        bool debugLogEnabled,
        bool autoUpdateEnabled)
    {
        Current.CompatibilityModeEnabled = compatibilityModeEnabled;
        Current.StartupEnabled = startupEnabled;
        Current.ColdStartEnabled = coldStartEnabled;
        Current.KeepTrayIconEnabled = keepTrayIconEnabled;
        Current.BackgroundPerformanceModeEnabled = backgroundPerformanceModeEnabled;
        Current.DebugLogEnabled = debugLogEnabled;
        Current.AutoUpdateEnabled = autoUpdateEnabled;
        Current = Normalize(Current);
        Save();
    }

    public void ResetToDefaults()
    {
        Current = AppConfigurationDefaults.CreateDefault();
        Save();
    }

    public void Save()
    {
        Current = Normalize(Current);
        AppServices.Log.IsEnabled = Current.DebugLogEnabled;
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(Current, AppConfigurationJsonContext.Default.AppConfiguration));
        AppServices.Log.Info($"配置已保存：{ConfigPath}");
        ConfigurationChanged?.Invoke(this, EventArgs.Empty);
    }

    private AppConfiguration LoadConfiguration()
    {
        if (!File.Exists(ConfigPath))
        {
            return AppConfigurationDefaults.CreateDefault();
        }

        try
        {
            var json = File.ReadAllText(ConfigPath);
            var config = JsonSerializer.Deserialize(json, AppConfigurationJsonContext.Default.AppConfiguration);
            return Normalize(config);
        }
        catch
        {
            return AppConfigurationDefaults.CreateDefault();
        }
    }

    private static AppConfiguration Normalize(AppConfiguration? config)
    {
        var normalized = AppConfigurationDefaults.CreateDefault();
        if (config is null)
        {
            return normalized;
        }

        var storedVersion = config.Version <= 0 ? 1 : config.Version;
        normalized.Version = AppConfigurationDefaults.CurrentVersion;
        normalized.OverlayDurationSeconds = config.OverlayDurationSeconds <= 0
            ? normalized.OverlayDurationSeconds
            : Math.Clamp(Math.Round(config.OverlayDurationSeconds * 2, MidpointRounding.AwayFromZero) / 2, 1, 10);
        normalized.VolumeOverlayDurationSeconds = config.VolumeOverlayDurationSeconds > 0
            ? Math.Clamp(Math.Round(config.VolumeOverlayDurationSeconds, 1, MidpointRounding.AwayFromZero), 0.2, 3)
            : normalized.VolumeOverlayDurationSeconds;
        normalized.OverlayOpacityPercent = config.OverlayOpacityPercent <= 0
            ? normalized.OverlayOpacityPercent
            : Math.Clamp(config.OverlayOpacityPercent, 20, 100);
        normalized.BrightnessStepPercent = config.BrightnessStepPercent <= 0
            ? normalized.BrightnessStepPercent
            : Math.Clamp(config.BrightnessStepPercent, 1, 25);
        normalized.VolumeStepPercent = config.VolumeStepPercent <= 0
            ? normalized.VolumeStepPercent
            : Math.Clamp(config.VolumeStepPercent, 1, 25);
        normalized.CompatibilityModeEnabled = config.CompatibilityModeEnabled;
        normalized.StartupEnabled = config.StartupEnabled;
        normalized.ColdStartEnabled = config.ColdStartEnabled;
        normalized.KeepTrayIconEnabled = config.KeepTrayIconEnabled;
        normalized.BackgroundPerformanceModeEnabled = storedVersion < 4
            ? normalized.BackgroundPerformanceModeEnabled
            : config.BackgroundPerformanceModeEnabled;
        normalized.DebugLogEnabled = config.DebugLogEnabled;
        normalized.AutoUpdateEnabled = config.AutoUpdateEnabled;
        normalized.DesktopKeyMappingEnabled = config.DesktopKeyMappingEnabled;
        normalized.DesktopKeyMapping = NormalizeDesktopKeyMapping(config.DesktopKeyMapping);
        normalized.ScriptSafetyWarningAccepted = config.ScriptSafetyWarningAccepted;
        normalized.RuntimePaths = (config.RuntimePaths ?? new RuntimePathConfig()).Clone();
        normalized.CustomHotkeys = config.CustomHotkeys
            .Select(NormalizeCustomHotkey)
            .Where(static hotkey => !string.IsNullOrWhiteSpace(hotkey.Name) || !string.IsNullOrWhiteSpace(hotkey.Hotkey))
            .ToList();
        normalized.RecentScriptRuns = config.RecentScriptRuns
            .Select(static result => result.Clone())
            .Take(MaxRecentScriptRuns)
            .ToList();

        if (!normalized.StartupEnabled)
        {
            normalized.ColdStartEnabled = false;
        }

        if (normalized.ColdStartEnabled)
        {
            normalized.KeepTrayIconEnabled = true;
        }

        foreach (var defaultMapping in normalized.KeyMappings)
        {
            var storedMapping = config.KeyMappings.FirstOrDefault(
                mapping => string.Equals(mapping.Key, defaultMapping.Key, StringComparison.OrdinalIgnoreCase));

            if (storedMapping is null)
            {
                continue;
            }

            defaultMapping.Action = Enum.IsDefined(storedMapping.Action)
                ? storedMapping.Action
                : HotKeyAction.Disabled;
            defaultMapping.SeekSeconds = Math.Clamp(storedMapping.SeekSeconds, 1, 60);
        }

        if (storedVersion < 2)
        {
            MigrateDefaultMediaKeys(normalized);
        }

        return normalized;
    }

    private static DesktopKeyMappingDisplayConfig NormalizeDesktopKeyMapping(DesktopKeyMappingDisplayConfig? config)
    {
        var normalized = new DesktopKeyMappingDisplayConfig();
        if (config is null)
        {
            return normalized;
        }

        normalized.IsVertical = config.IsVertical;
        normalized.X = Math.Clamp(config.X, -10000, 10000);
        normalized.Y = Math.Clamp(config.Y, -10000, 10000);
        normalized.Width = Math.Clamp(config.Width, 320, 1600);
        normalized.Height = Math.Clamp(config.Height, 90, 900);
        normalized.OpacityPercent = Math.Clamp(config.OpacityPercent, 0, 100);
        normalized.TextOpacityPercent = Math.Clamp(config.TextOpacityPercent, 0, 100);
        normalized.IconOpacityPercent = Math.Clamp(config.IconOpacityPercent, 0, 100);
        normalized.BackgroundColor = HexColorHelper.NormalizeRgb(config.BackgroundColor, normalized.BackgroundColor);
        normalized.TextColor = HexColorHelper.NormalizeRgb(config.TextColor, normalized.TextColor);
        normalized.IconColor = HexColorHelper.NormalizeRgb(config.IconColor, normalized.IconColor);
        normalized.HighlightColor = HexColorHelper.NormalizeRgb(config.HighlightColor, normalized.HighlightColor);
        normalized.IsLocked = config.IsLocked;
        return normalized;
    }

    private static CustomHotkeyConfig NormalizeCustomHotkey(CustomHotkeyConfig hotkey)
    {
        var normalized = hotkey.Clone();
        if (string.IsNullOrWhiteSpace(normalized.Id))
        {
            normalized.Id = Guid.NewGuid().ToString("N");
        }

        normalized.Name = string.IsNullOrWhiteSpace(normalized.Name) ? "未命名脚本" : normalized.Name.Trim();
        normalized.Hotkey = HotkeyParser.NormalizeHotkeyText(normalized.Hotkey);
        normalized.TimeoutSeconds = Math.Clamp(normalized.TimeoutSeconds, 1, 3600);
        normalized.ScriptType = Enum.IsDefined(normalized.ScriptType) ? normalized.ScriptType : ScriptType.WindowsShell;
        normalized.ScriptMode = Enum.IsDefined(normalized.ScriptMode) ? normalized.ScriptMode : ScriptMode.Inline;
        normalized.RunWindowMode = Enum.IsDefined(normalized.RunWindowMode) ? normalized.RunWindowMode : RunWindowMode.Hidden;
        normalized.ConcurrencyPolicy = Enum.IsDefined(normalized.ConcurrencyPolicy) ? normalized.ConcurrencyPolicy : ConcurrencyPolicy.IgnoreIfRunning;
        return normalized;
    }

    private static void MigrateDefaultMediaKeys(AppConfiguration config)
    {
        var f7 = config.KeyMappings.FirstOrDefault(static mapping => mapping.Key == "F7");
        if (f7 is { Action: HotKeyAction.MediaRewind, SeekSeconds: 2 })
        {
            f7.Action = HotKeyAction.MediaPrevious;
        }

        var f9 = config.KeyMappings.FirstOrDefault(static mapping => mapping.Key == "F9");
        if (f9 is { Action: HotKeyAction.MediaFastForward, SeekSeconds: 2 })
        {
            f9.Action = HotKeyAction.MediaNext;
        }
    }
}
