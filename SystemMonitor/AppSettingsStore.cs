using System.IO;
using System.Text.Json;

namespace SystemMonitor;

internal sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PCSystemMonitor",
        "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(_settingsFilePath);
            return JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var directoryPath = Path.GetDirectoryName(_settingsFilePath);

            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            var json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
        }
    }
}

internal sealed class AppSettings
{
    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public double WindowSize { get; set; } = 620;

    public bool ShowCpuGauge { get; set; } = true;

    public bool ShowMemoryGauge { get; set; } = true;

    public bool ShowDiskGauge { get; set; } = true;

    public bool ShowGpuGauge { get; set; } = true;

    public bool ShowBatteryGauge { get; set; } = true;

    public bool ShowTemperatureGauge { get; set; } = true;

    public GpuDisplayMode GpuDisplayMode { get; set; } = GpuDisplayMode.Load;

    public DashboardLayoutMode LayoutMode { get; set; } = DashboardLayoutMode.Horizontal;

    public bool IsHorizontalLayout { get; set; } = true;

    public bool UseFahrenheit { get; set; }

    public bool StartWithWindows { get; set; }

    public bool LockPosition { get; set; }

    public bool AlwaysOnTop { get; set; }

    public double WindowOpacityPercent { get; set; } = 100;
}
