using System.Globalization;
using Microsoft.Win32;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Settings;

/// <summary>Keeps the feature settings as one JSON string in an HKCU registry value.</summary>
public sealed class FeatureSettingsStore(TimeProvider time, string regPath = FeatureSettingsStore.DefaultRegPath)
    : IFeatureSettingsStore
{
    public const string DefaultRegPath = @"Software\WindowsMetrics\Features";
    public const string ValueName = "settings";

    public FeatureSettings Load()
    {
        object? value;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(regPath);
            value = key?.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Error(ex, "Cannot read the settings from the registry; using the defaults");
            return new FeatureSettings();
        }

        if (value is null)
        {
            FeatureLog.Settings.Information("No saved settings; using the defaults");
            return new FeatureSettings();
        }

        try
        {
            if (value is string json)
            {
                return FeatureSettingsJson.Deserialize(json);
            }

            FeatureLog.Settings.Error("The settings value is not a string ({Type})", value.GetType().Name);
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Error(ex, "The settings value is broken");
        }

        MoveAsideBroken();
        return new FeatureSettings();
    }

    public bool Save(FeatureSettings settings)
    {
        try
        {
            string json = FeatureSettingsJson.Serialize(settings);
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(regPath);
            key.SetValue(ValueName, json, RegistryValueKind.String);
            return true;
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Error(ex, "Cannot save the settings");
            return false;
        }
    }

    private void MoveAsideBroken()
    {
        string name = ValueName + ".broken-"
            + time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(regPath);
            object? broken = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (broken is null)
            {
                return;
            }

            key.SetValue(name, broken, key.GetValueKind(ValueName));
            key.DeleteValue(ValueName);
            FeatureLog.Settings.Error("Moved the broken settings value to {Name}", name);
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Error(ex, "Cannot move the broken settings value aside");
        }
    }
}
