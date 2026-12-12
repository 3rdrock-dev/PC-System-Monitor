using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SystemMonitor
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private const double MinimumWindowSize = 75;
        private const double MaximumWindowSize = 1000;
        private const double MinimumWindowOpacityPercent = 20;
        private const double MaximumWindowOpacityPercent = 100;
        private const double GaugeMarginSize = 12;
        private const double WindowPaddingSize = 32;
        private const string StartupRegistryValueName = "PC System Monitor";

        private readonly DispatcherTimer _refreshTimer;
        private readonly AppSettingsStore _settingsStore = new();
        private readonly CpuUsageSampler _cpuUsageSampler = new();
        private readonly MemoryUsageSampler _memoryUsageSampler = new();
        private readonly DiskUsageSampler _diskUsageSampler = new();
        private readonly GpuUsageSampler _gpuUsageSampler = new();
        private readonly BatteryStatusSampler _batteryStatusSampler = new();
        private readonly CpuTemperatureSampler _cpuTemperatureSampler = new();
        private readonly GaugeViewModel _cpuGauge;
        private readonly GaugeViewModel _memoryGauge;
        private readonly GaugeViewModel _diskGauge;
        private readonly GaugeViewModel _gpuGauge;
        private readonly GaugeViewModel _batteryGauge;
        private readonly GaugeViewModel _temperatureGauge;
        private GpuDisplayMode _gpuDisplayMode;
        private DashboardLayoutMode _layoutMode;
        private TemperatureReading? _lastTemperatureReading;
        private bool _showCpuGauge;
        private bool _showMemoryGauge;
        private bool _showDiskGauge;
        private bool _showGpuGauge;
        private bool _showBatteryGauge;
        private bool _showTemperatureGauge;
        private bool _startWithWindows;
        private bool _useFahrenheit;
        private bool _lockPosition;
        private bool _alwaysOnTop;
        private double _windowOpacityPercent;
        private double? _windowLeft;
        private double? _windowTop;
        private double _windowSize;

        public MainWindow()
        {
            InitializeComponent();

            var settings = _settingsStore.Load();
            _showCpuGauge = settings.ShowCpuGauge;
            _showMemoryGauge = settings.ShowMemoryGauge;
            _showDiskGauge = settings.ShowDiskGauge;
            _showGpuGauge = settings.ShowGpuGauge;
            _showBatteryGauge = settings.ShowBatteryGauge;
            _showTemperatureGauge = settings.ShowTemperatureGauge;
            _gpuDisplayMode = settings.GpuDisplayMode;
            _layoutMode = settings.LayoutMode switch
            {
                DashboardLayoutMode.Vertical or DashboardLayoutMode.ThreeByTwo or DashboardLayoutMode.TwoByThree => settings.LayoutMode,
                _ when !settings.IsHorizontalLayout => DashboardLayoutMode.Vertical,
                _ => DashboardLayoutMode.Horizontal
            };
            _useFahrenheit = settings.UseFahrenheit;
            _lockPosition = settings.LockPosition;
            _alwaysOnTop = settings.AlwaysOnTop;
            _windowOpacityPercent = CoerceWindowOpacityPercent(settings.WindowOpacityPercent);
            _windowLeft = settings.WindowLeft;
            _windowTop = settings.WindowTop;
            _windowSize = CoerceWindowSize(settings.WindowSize);
            _startWithWindows = IsStartupEnabled();

            _cpuGauge = new GaugeViewModel("CPU", GaugeBrushes.LabelAccent);
            _memoryGauge = new GaugeViewModel("MEM", GaugeBrushes.LabelAccent);
            _diskGauge = new GaugeViewModel("DISK", GaugeBrushes.LabelAccent);
            _gpuGauge = new GaugeViewModel("GPU", GaugeBrushes.LabelAccent);
            _batteryGauge = new GaugeViewModel("BATT", GaugeBrushes.LabelAccent);
            _temperatureGauge = new GaugeViewModel("TEMP", GaugeBrushes.LabelAccent);

            _cpuGauge.ValueFontSize = 46;
            _cpuGauge.SecondaryValueFontSize = 18;
            _cpuGauge.LabelFontSize = 32;
            _memoryGauge.ValueFontSize = 43.7;
            _memoryGauge.SecondaryValueFontSize = 18;
            _memoryGauge.LabelFontSize = 32;
            _diskGauge.ValueFontSize = 46;
            _diskGauge.SecondaryValueFontSize = 18;
            _diskGauge.LabelFontSize = 32;
            _gpuGauge.ValueFontSize = 46;
            _gpuGauge.SecondaryValueFontSize = 18;
            _gpuGauge.LabelFontSize = 32;
            _batteryGauge.ValueFontSize = 46;
            _batteryGauge.SecondaryValueFontSize = 18;
            _batteryGauge.LabelFontSize = 32;
            _temperatureGauge.ValueFontSize = 46;
            _temperatureGauge.SecondaryValueFontSize = 16;
            _temperatureGauge.LabelFontSize = 32;

            Gauges.Add(_cpuGauge);
            Gauges.Add(_memoryGauge);
            Gauges.Add(_diskGauge);
            Gauges.Add(_gpuGauge);
            Gauges.Add(_batteryGauge);
            Gauges.Add(_temperatureGauge);

            _cpuGauge.Update(0, "0%", null, GaugeBrushes.Normal);
            _memoryGauge.Update(0, "0.0/0.0", "GB (0%)", GaugeBrushes.Normal);
            _diskGauge.Update(0, "0.0/0.0", "GB (0%)", GaugeBrushes.Normal);
            _gpuGauge.Update(0, "0%", "No GPU", GaugeBrushes.Normal);
            _batteryGauge.Update(0, "--%", "No battery", GaugeBrushes.Normal);
            _temperatureGauge.Update(0, GetTemperaturePlaceholder(), "CPU sensor", GaugeBrushes.Normal);

            ApplyGaugeLayout();
            ApplyWindowSize();
            ApplyGaugeVisibility();
            RestoreWindowPosition();

            Topmost = _alwaysOnTop;
            Opacity = _windowOpacityPercent / 100d;

            DataContext = this;

            _refreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };

            _refreshTimer.Tick += RefreshTimer_Tick;
            Loaded += MainWindow_Loaded;
            LocationChanged += MainWindow_LocationChanged;
            Closed += MainWindow_Closed;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<GaugeViewModel> Gauges { get; } = [];

        public bool ShowCpuGauge
        {
            get => _showCpuGauge;
            set
            {
                if (_showCpuGauge == value)
                {
                    return;
                }

                _showCpuGauge = value;
                _cpuGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool IsGpuLoadModeSelected
        {
            get => _gpuDisplayMode == GpuDisplayMode.Load;
            set
            {
                if (!value || _gpuDisplayMode == GpuDisplayMode.Load)
                {
                    return;
                }

                _gpuDisplayMode = GpuDisplayMode.Load;
                RefreshGpuDisplay();
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsGpuTemperatureModeSelected));
                OnPropertyChanged(nameof(IsGpuMemoryModeSelected));
                SaveSettings();
            }
        }

        public bool IsGpuTemperatureModeSelected
        {
            get => _gpuDisplayMode == GpuDisplayMode.Temperature;
            set
            {
                if (!value || _gpuDisplayMode == GpuDisplayMode.Temperature)
                {
                    return;
                }

                _gpuDisplayMode = GpuDisplayMode.Temperature;
                RefreshGpuDisplay();
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsGpuLoadModeSelected));
                OnPropertyChanged(nameof(IsGpuMemoryModeSelected));
                SaveSettings();
            }
        }

        public bool IsGpuMemoryModeSelected
        {
            get => _gpuDisplayMode == GpuDisplayMode.Memory;
            set
            {
                if (!value || _gpuDisplayMode == GpuDisplayMode.Memory)
                {
                    return;
                }

                _gpuDisplayMode = GpuDisplayMode.Memory;
                RefreshGpuDisplay();
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsGpuLoadModeSelected));
                OnPropertyChanged(nameof(IsGpuTemperatureModeSelected));
                SaveSettings();
            }
        }

        public bool IsCelsiusSelected
        {
            get => !_useFahrenheit;
            set
            {
                if (!value || !_useFahrenheit)
                {
                    return;
                }

                _useFahrenheit = false;
                UpdateTemperatureDisplay(_lastTemperatureReading);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsFahrenheitSelected));
                SaveSettings();
            }
        }

        public bool IsFahrenheitSelected
        {
            get => _useFahrenheit;
            set
            {
                if (!value || _useFahrenheit)
                {
                    return;
                }

                _useFahrenheit = true;
                UpdateTemperatureDisplay(_lastTemperatureReading);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsCelsiusSelected));
                SaveSettings();
            }
        }

        public bool ShowMemoryGauge
        {
            get => _showMemoryGauge;
            set
            {
                if (_showMemoryGauge == value)
                {
                    return;
                }

                _showMemoryGauge = value;
                _memoryGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool ShowDiskGauge
        {
            get => _showDiskGauge;
            set
            {
                if (_showDiskGauge == value)
                {
                    return;
                }

                _showDiskGauge = value;
                _diskGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool ShowGpuGauge
        {
            get => _showGpuGauge;
            set
            {
                if (_showGpuGauge == value)
                {
                    return;
                }

                _showGpuGauge = value;
                _gpuGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool ShowBatteryGauge
        {
            get => _showBatteryGauge;
            set
            {
                if (_showBatteryGauge == value)
                {
                    return;
                }

                _showBatteryGauge = value;
                _batteryGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool ShowTemperatureGauge
        {
            get => _showTemperatureGauge;
            set
            {
                if (_showTemperatureGauge == value)
                {
                    return;
                }

                _showTemperatureGauge = value;
                _temperatureGauge.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool IsHorizontalLayout
        {
            get => _layoutMode == DashboardLayoutMode.Horizontal;
            set
            {
                if (!value || _layoutMode == DashboardLayoutMode.Horizontal)
                {
                    return;
                }

                SetLayoutMode(DashboardLayoutMode.Horizontal, nameof(IsVerticalLayout), nameof(IsThreeByTwoLayout), nameof(IsTwoByThreeLayout));
            }
        }

        public bool IsVerticalLayout
        {
            get => _layoutMode == DashboardLayoutMode.Vertical;
            set
            {
                if (!value || _layoutMode == DashboardLayoutMode.Vertical)
                {
                    return;
                }

                SetLayoutMode(DashboardLayoutMode.Vertical, nameof(IsHorizontalLayout), nameof(IsThreeByTwoLayout), nameof(IsTwoByThreeLayout));
            }
        }

        public bool IsThreeByTwoLayout
        {
            get => _layoutMode == DashboardLayoutMode.ThreeByTwo;
            set
            {
                if (!value || _layoutMode == DashboardLayoutMode.ThreeByTwo)
                {
                    return;
                }

                SetLayoutMode(DashboardLayoutMode.ThreeByTwo, nameof(IsHorizontalLayout), nameof(IsVerticalLayout), nameof(IsTwoByThreeLayout));
            }
        }

        public bool IsTwoByThreeLayout
        {
            get => _layoutMode == DashboardLayoutMode.TwoByThree;
            set
            {
                if (!value || _layoutMode == DashboardLayoutMode.TwoByThree)
                {
                    return;
                }

                SetLayoutMode(DashboardLayoutMode.TwoByThree, nameof(IsHorizontalLayout), nameof(IsVerticalLayout), nameof(IsThreeByTwoLayout));
            }
        }

        public bool StartWithWindows
        {
            get => _startWithWindows;
            set
            {
                if (_startWithWindows == value)
                {
                    return;
                }

                _startWithWindows = value;
                SetStartupEnabled(value);
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool LockPosition
        {
            get => _lockPosition;
            set
            {
                if (_lockPosition == value)
                {
                    return;
                }

                _lockPosition = value;
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public bool AlwaysOnTop
        {
            get => _alwaysOnTop;
            set
            {
                if (_alwaysOnTop == value)
                {
                    return;
                }

                _alwaysOnTop = value;
                Topmost = value;
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public double WindowOpacityPercent
        {
            get => _windowOpacityPercent;
            set
            {
                var coercedValue = CoerceWindowOpacityPercent(value);

                if (Math.Abs(_windowOpacityPercent - coercedValue) < 0.5)
                {
                    return;
                }

                _windowOpacityPercent = coercedValue;
                Opacity = coercedValue / 100d;
                OnPropertyChanged();
                SaveSettings();
            }
        }

        public double WindowSize
        {
            get => _windowSize;
            set
            {
                var coercedValue = CoerceWindowSize(value);

                if (Math.Abs(_windowSize - coercedValue) < 0.5)
                {
                    return;
                }

                _windowSize = coercedValue;
                ApplyWindowSize();
                OnPropertyChanged();
                SaveSettings();
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            _cpuUsageSampler.Prime();
            UpdateMemoryDisplay(_memoryUsageSampler.GetSnapshot());
            UpdateDiskDisplay(_diskUsageSampler.GetSnapshot());
            RefreshGpuDisplay();
            UpdateBatteryDisplay(_batteryStatusSampler.GetReading());
            UpdateTemperatureDisplay(_cpuTemperatureSampler.GetReading());
            _refreshTimer.Start();
        }

        private void MainWindow_Closed(object? sender, EventArgs e)
        {
            CaptureWindowPosition();
            SaveSettings();
            _refreshTimer.Stop();
            _gpuUsageSampler.Dispose();
            _cpuTemperatureSampler.Dispose();
        }

        private void MainWindow_LocationChanged(object? sender, EventArgs e)
        {
            CaptureWindowPosition();
        }

        private void RefreshTimer_Tick(object? sender, EventArgs e)
        {
            UpdateCpuDisplay(_cpuUsageSampler.GetNextValue());
            UpdateMemoryDisplay(_memoryUsageSampler.GetSnapshot());
            UpdateDiskDisplay(_diskUsageSampler.GetSnapshot());
            RefreshGpuDisplay();
            UpdateBatteryDisplay(_batteryStatusSampler.GetReading());
            UpdateTemperatureDisplay(_cpuTemperatureSampler.GetReading());
        }

        private void UpdateCpuDisplay(double cpuUsage)
        {
            var roundedUsage = Math.Clamp((int)Math.Round(cpuUsage, MidpointRounding.AwayFromZero), 0, 100);
            _cpuGauge.Update(roundedUsage, $"{roundedUsage}%", "Total usage", GaugeBrushes.GetUsageBrush(roundedUsage));
        }

        private void UpdateMemoryDisplay(MemoryUsageSnapshot snapshot)
        {
            var roundedUsage = Math.Clamp((int)Math.Round(snapshot.UsagePercentage, MidpointRounding.AwayFromZero), 0, 100);
            _memoryGauge.Update(
                roundedUsage,
                $"{snapshot.UsedGigabytes:0.0}/{snapshot.TotalGigabytes:0.0}",
                $"GB ({roundedUsage}%)",
                GaugeBrushes.GetUsageBrush(roundedUsage));
        }

        private void UpdateDiskDisplay(DiskUsageSnapshot snapshot)
        {
            var roundedUsage = Math.Clamp((int)Math.Round(snapshot.UsagePercentage, MidpointRounding.AwayFromZero), 0, 100);
            _diskGauge.Update(
                roundedUsage,
                $"{snapshot.UsedCapacity:0.0}/{snapshot.TotalCapacity:0.0}",
                $"{snapshot.Unit} ({roundedUsage}%)",
                GaugeBrushes.GetUsageBrush(roundedUsage));
        }

        private void RefreshGpuDisplay()
        {
            UpdateGpuDisplay(_gpuUsageSampler.GetReading(_gpuDisplayMode));
        }

        private void UpdateGpuDisplay(GpuReading reading)
        {
            if (!reading.IsAvailable)
            {
                _gpuGauge.Update(0, GetGpuPlaceholder(), reading.UnavailableReason, GaugeBrushes.Normal);
                return;
            }

            switch (reading.Mode)
            {
                case GpuDisplayMode.Temperature:
                    var profile = GetTemperatureProfile(reading.PrimaryValue);
                    _gpuGauge.Update(
                        profile.GaugePercentage,
                        FormatTemperature(reading.PrimaryValue),
                        FormatTemperatureSensorName(reading.Label),
                        profile.Brush);
                    return;

                case GpuDisplayMode.Memory:
                    var roundedMemoryUsage = Math.Clamp((int)Math.Round(reading.GaugePercentage, MidpointRounding.AwayFromZero), 0, 100);
                    var memoryValueText = reading.TotalValue.HasValue
                        ? $"{reading.PrimaryValue:0.0}/{reading.TotalValue.Value:0.0}"
                        : $"{roundedMemoryUsage}%";
                    var memorySecondaryText = reading.TotalValue.HasValue
                        ? $"{reading.Unit} ({roundedMemoryUsage}%)"
                        : FormatHardwareName(reading.Label);

                    _gpuGauge.Update(
                        roundedMemoryUsage,
                        memoryValueText,
                        memorySecondaryText,
                        GaugeBrushes.GetUsageBrush(roundedMemoryUsage));
                    return;

                default:
                    var roundedUsage = Math.Clamp((int)Math.Round(reading.GaugePercentage, MidpointRounding.AwayFromZero), 0, 100);
                    _gpuGauge.Update(
                        roundedUsage,
                        $"{roundedUsage}%",
                        FormatHardwareName(reading.Label),
                        GaugeBrushes.GetUsageBrush(roundedUsage));
                    return;
            }
        }

        private void UpdateBatteryDisplay(BatteryStatusReading reading)
        {
            if (!reading.IsAvailable)
            {
                _batteryGauge.Update(0, "--%", reading.StatusText, GaugeBrushes.Normal);
                return;
            }

            var roundedPercentage = Math.Clamp((int)Math.Round(reading.Percentage, MidpointRounding.AwayFromZero), 0, 100);
            _batteryGauge.Update(
                roundedPercentage,
                $"{roundedPercentage}%",
                reading.StatusText,
                GaugeBrushes.GetBatteryBrush(roundedPercentage, reading.IsCharging));
        }

        private void UpdateTemperatureDisplay(TemperatureReading? reading)
        {
            _lastTemperatureReading = reading;

            if (reading is null)
            {
                _temperatureGauge.Update(0, GetTemperaturePlaceholder(), "No sensor", GaugeBrushes.Normal);
                return;
            }

            var clampedTemperature = Math.Clamp(reading.Value.Celsius, 0, 100);
            var temperatureProfile = GetTemperatureProfile(clampedTemperature);

            _temperatureGauge.Update(
                temperatureProfile.GaugePercentage,
                FormatTemperature(clampedTemperature),
                temperatureProfile.Description,
                temperatureProfile.Brush);
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_lockPosition)
            {
                return;
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void CloseMenuItem_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var about = new AboutWindow { Owner = this };
            about.ShowDialog();
        }

        private void ApplyGaugeVisibility()
        {
            _cpuGauge.Visibility = _showCpuGauge ? Visibility.Visible : Visibility.Collapsed;
            _memoryGauge.Visibility = _showMemoryGauge ? Visibility.Visible : Visibility.Collapsed;
            _diskGauge.Visibility = _showDiskGauge ? Visibility.Visible : Visibility.Collapsed;
            _gpuGauge.Visibility = _showGpuGauge ? Visibility.Visible : Visibility.Collapsed;
            _batteryGauge.Visibility = _showBatteryGauge ? Visibility.Visible : Visibility.Collapsed;
            _temperatureGauge.Visibility = _showTemperatureGauge ? Visibility.Visible : Visibility.Collapsed;
            ApplyWindowSize();
        }

        private void ApplyGaugeLayout()
        {
            FrameworkElementFactory panelFactory;

            if (_layoutMode is DashboardLayoutMode.ThreeByTwo or DashboardLayoutMode.TwoByThree)
            {
                panelFactory = new FrameworkElementFactory(typeof(WrapPanel));
                panelFactory.SetValue(WrapPanel.OrientationProperty, Orientation.Horizontal);
            }
            else
            {
                panelFactory = new FrameworkElementFactory(typeof(StackPanel));
                panelFactory.SetValue(StackPanel.OrientationProperty, _layoutMode == DashboardLayoutMode.Horizontal ? Orientation.Horizontal : Orientation.Vertical);
            }

            GaugeItemsControl.ItemsPanel = new ItemsPanelTemplate(panelFactory);
        }

        private void ApplyWindowSize()
        {
            var visibleGaugeCount = GetVisibleGaugeCount();
            var gaugeCount = Math.Max(visibleGaugeCount, 1);
            var singleGaugeSpan = _windowSize + GaugeMarginSize;
            var columns = 1;
            var rows = 1;

            switch (_layoutMode)
            {
                case DashboardLayoutMode.Horizontal:
                    columns = gaugeCount;
                    rows = 1;
                    GaugeItemsControl.Width = double.NaN;
                    GaugeItemsControl.Height = double.NaN;
                    break;

                case DashboardLayoutMode.Vertical:
                    columns = 1;
                    rows = gaugeCount;
                    GaugeItemsControl.Width = double.NaN;
                    GaugeItemsControl.Height = double.NaN;
                    break;

                case DashboardLayoutMode.ThreeByTwo:
                    columns = Math.Min(3, gaugeCount);
                    rows = (int)Math.Ceiling(gaugeCount / 3d);
                    GaugeItemsControl.Width = columns * singleGaugeSpan;
                    GaugeItemsControl.Height = double.NaN;
                    break;

                case DashboardLayoutMode.TwoByThree:
                    columns = Math.Min(2, gaugeCount);
                    rows = (int)Math.Ceiling(gaugeCount / 2d);
                    GaugeItemsControl.Width = columns * singleGaugeSpan;
                    GaugeItemsControl.Height = double.NaN;
                    break;
            }

            Width = (columns * singleGaugeSpan) + WindowPaddingSize;
            Height = (rows * singleGaugeSpan) + WindowPaddingSize;
        }

        private void SaveSettings()
        {
            _settingsStore.Save(new AppSettings
            {
                WindowLeft = _windowLeft,
                WindowTop = _windowTop,
                WindowSize = _windowSize,
                ShowCpuGauge = _showCpuGauge,
                ShowMemoryGauge = _showMemoryGauge,
                ShowDiskGauge = _showDiskGauge,
                ShowGpuGauge = _showGpuGauge,
                ShowBatteryGauge = _showBatteryGauge,
                ShowTemperatureGauge = _showTemperatureGauge,
                GpuDisplayMode = _gpuDisplayMode,
                LayoutMode = _layoutMode,
                IsHorizontalLayout = _layoutMode != DashboardLayoutMode.Vertical,
                UseFahrenheit = _useFahrenheit,
                StartWithWindows = _startWithWindows,
                LockPosition = _lockPosition,
                AlwaysOnTop = _alwaysOnTop,
                WindowOpacityPercent = _windowOpacityPercent
            });
        }

        private void RestoreWindowPosition()
        {
            if (!_windowLeft.HasValue || !_windowTop.HasValue)
            {
                return;
            }

            var left = _windowLeft.Value;
            var top = _windowTop.Value;

            if (double.IsNaN(left) || double.IsInfinity(left) || double.IsNaN(top) || double.IsInfinity(top))
            {
                return;
            }

            var maxLeft = SystemParameters.VirtualScreenLeft + Math.Max(SystemParameters.VirtualScreenWidth - Width, 0);
            var maxTop = SystemParameters.VirtualScreenTop + Math.Max(SystemParameters.VirtualScreenHeight - Height, 0);

            Left = Math.Clamp(left, SystemParameters.VirtualScreenLeft, maxLeft);
            Top = Math.Clamp(top, SystemParameters.VirtualScreenTop, maxTop);
            WindowStartupLocation = WindowStartupLocation.Manual;
        }

        private void CaptureWindowPosition()
        {
            if (!IsLoaded)
            {
                return;
            }

            _windowLeft = Left;
            _windowTop = Top;
        }

        private void SetLayoutMode(DashboardLayoutMode layoutMode, params string[] additionalPropertyNames)
        {
            _layoutMode = layoutMode;
            ApplyGaugeLayout();
            ApplyWindowSize();
            OnPropertyChanged(nameof(IsHorizontalLayout));
            OnPropertyChanged(nameof(IsVerticalLayout));
            OnPropertyChanged(nameof(IsThreeByTwoLayout));
            OnPropertyChanged(nameof(IsTwoByThreeLayout));

            foreach (var propertyName in additionalPropertyNames)
            {
                OnPropertyChanged(propertyName);
            }

            SaveSettings();
        }

        private string FormatTemperature(double temperatureCelsius)
        {
            if (_useFahrenheit)
            {
                var fahrenheit = (temperatureCelsius * 9 / 5) + 32;
                return $"{Math.Round(fahrenheit, MidpointRounding.AwayFromZero):0}°F";
            }

            return $"{Math.Round(temperatureCelsius, MidpointRounding.AwayFromZero):0}°C";
        }

        private string GetTemperaturePlaceholder()
        {
            return _useFahrenheit ? "--°F" : "--°C";
        }

        private string GetGpuPlaceholder()
        {
            return _gpuDisplayMode switch
            {
                GpuDisplayMode.Temperature => GetTemperaturePlaceholder(),
                GpuDisplayMode.Memory => "--",
                _ => "0%"
            };
        }

        private static TemperatureDisplayProfile GetTemperatureProfile(double temperatureCelsius)
        {
            if (temperatureCelsius >= 100)
            {
                return new TemperatureDisplayProfile(100, "Critical", GaugeBrushes.Danger);
            }

            if (temperatureCelsius >= 90)
            {
                return new TemperatureDisplayProfile(temperatureCelsius, "Danger zone", GaugeBrushes.Danger);
            }

            if (temperatureCelsius >= 85)
            {
                return new TemperatureDisplayProfile(temperatureCelsius, "Hot / Warning", GaugeBrushes.Warning);
            }

            if (temperatureCelsius >= 75)
            {
                return new TemperatureDisplayProfile(temperatureCelsius, "Warm / Hot", GaugeBrushes.Warning);
            }

            if (temperatureCelsius >= 60)
            {
                return new TemperatureDisplayProfile(temperatureCelsius, "Under load", GaugeBrushes.Normal);
            }

            return new TemperatureDisplayProfile(Math.Max(temperatureCelsius, 30), "Cool / Normal", GaugeBrushes.Normal);
        }

        private static string FormatHardwareName(string hardwareName)
        {
            if (string.IsNullOrWhiteSpace(hardwareName))
            {
                return "GPU load";
            }

            return hardwareName.Length <= 16
                ? hardwareName
                : $"{hardwareName[..13]}...";
        }

        private static string FormatTemperatureSensorName(string sensorName)
        {
            if (string.IsNullOrWhiteSpace(sensorName))
            {
                return "Sensor";
            }

            return sensorName.Length <= 16
                ? sensorName
                : $"{sensorName[..13]}...";
        }

        private int GetVisibleGaugeCount()
        {
            var visibleGaugeCount = 0;

            foreach (var gauge in Gauges)
            {
                if (gauge.Visibility == Visibility.Visible)
                {
                    visibleGaugeCount++;
                }
            }

            return visibleGaugeCount;
        }

        private static double CoerceWindowSize(double value)
        {
            return Math.Clamp(value, MinimumWindowSize, MaximumWindowSize);
        }

        private static double CoerceWindowOpacityPercent(double value)
        {
            return Math.Clamp(value, MinimumWindowOpacityPercent, MaximumWindowOpacityPercent);
        }

        private static bool IsStartupEnabled()
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: false);
            var currentValue = runKey?.GetValue(StartupRegistryValueName) as string;
            var expectedValue = GetStartupCommand();
            return string.Equals(currentValue, expectedValue, StringComparison.OrdinalIgnoreCase);
        }

        private static void SetStartupEnabled(bool isEnabled)
        {
            using var runKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");

            if (runKey is null)
            {
                return;
            }

            if (isEnabled)
            {
                runKey.SetValue(StartupRegistryValueName, GetStartupCommand());
                return;
            }

            runKey.DeleteValue(StartupRegistryValueName, throwOnMissingValue: false);
        }

        private static string GetStartupCommand()
        {
            return $"\"{Environment.ProcessPath ?? string.Empty}\"";
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public sealed class GaugeViewModel : INotifyPropertyChanged
    {
        private double _labelFontSize = 34;
        private double _secondaryValueFontSize = 22;
        private string _valueText = string.Empty;
        private double _valueFontSize = 56;
        private string _secondaryValueText = string.Empty;
        private Visibility _secondaryTextVisibility = Visibility.Collapsed;
        private Visibility _visibility = Visibility.Visible;

        public GaugeViewModel(string label, Brush labelBrush)
        {
            Label = label;
            LabelBrush = labelBrush;

            BuildTickMarks();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Label { get; }

        public Brush LabelBrush { get; }

        public double LabelFontSize
        {
            get => _labelFontSize;
            set
            {
                if (Math.Abs(_labelFontSize - value) < 0.1)
                {
                    return;
                }

                _labelFontSize = value;
                OnPropertyChanged();
            }
        }

        public double SecondaryValueFontSize
        {
            get => _secondaryValueFontSize;
            set
            {
                if (Math.Abs(_secondaryValueFontSize - value) < 0.1)
                {
                    return;
                }

                _secondaryValueFontSize = value;
                OnPropertyChanged();
            }
        }

        public Visibility Visibility
        {
            get => _visibility;
            set
            {
                if (_visibility == value)
                {
                    return;
                }

                _visibility = value;
                OnPropertyChanged();
            }
        }

        public string SecondaryValueText
        {
            get => _secondaryValueText;
            private set
            {
                if (_secondaryValueText == value)
                {
                    return;
                }

                _secondaryValueText = value;
                OnPropertyChanged();
            }
        }

        public Visibility SecondaryTextVisibility
        {
            get => _secondaryTextVisibility;
            private set
            {
                if (_secondaryTextVisibility == value)
                {
                    return;
                }

                _secondaryTextVisibility = value;
                OnPropertyChanged();
            }
        }

        public ObservableCollection<GaugeTickMark> Ticks { get; } = [];

        public double ValueFontSize
        {
            get => _valueFontSize;
            set
            {
                if (Math.Abs(_valueFontSize - value) < 0.1)
                {
                    return;
                }

                _valueFontSize = value;
                OnPropertyChanged();
            }
        }

        public string ValueText
        {
            get => _valueText;
            private set
            {
                if (_valueText == value)
                {
                    return;
                }

                _valueText = value;
                OnPropertyChanged();
            }
        }

        public void Update(double value, string valueText, string? secondaryValueText, Brush usedBrush)
        {
            var roundedValue = Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 100);

            ValueText = valueText;
            SecondaryValueText = secondaryValueText ?? string.Empty;
            SecondaryTextVisibility = string.IsNullOrWhiteSpace(secondaryValueText)
                ? Visibility.Collapsed
                : Visibility.Visible;

            for (var tickIndex = 0; tickIndex < Ticks.Count; tickIndex++)
            {
                Ticks[tickIndex].SetState(tickIndex < roundedValue, usedBrush);
            }
        }

        private void BuildTickMarks()
        {
            const double radius = 118;
            const double startAngle = 126;
            const double sweepAngle = 288;
            var angleStep = sweepAngle / 99;

            for (var tickIndex = 0; tickIndex < 100; tickIndex++)
            {
                var angle = startAngle + (tickIndex * angleStep);
                var radians = angle * Math.PI / 180;

                Ticks.Add(new GaugeTickMark
                {
                    Angle = angle + 90,
                    OffsetX = Math.Cos(radians) * radius,
                    OffsetY = Math.Sin(radians) * radius
                });
            }
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public sealed class GaugeTickMark : INotifyPropertyChanged
    {
        private static readonly Brush FreeBrush = CreateBrush(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF));

        private Brush _brush = FreeBrush;

        public event PropertyChangedEventHandler? PropertyChanged;

        public double Angle { get; init; }

        public Brush Brush
        {
            get => _brush;
            private set
            {
                if (ReferenceEquals(_brush, value))
                {
                    return;
                }

                _brush = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Brush)));
            }
        }

        public double OffsetX { get; init; }

        public double OffsetY { get; init; }

        public void SetState(bool isUsed, Brush usedBrush)
        {
            Brush = isUsed ? usedBrush : FreeBrush;
        }

        private static SolidColorBrush CreateBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    internal static class GaugeBrushes
    {
        public static Brush Normal { get; } = CreateBrush(Color.FromRgb(0x78, 0xB2, 0xFF));

        public static Brush LabelAccent { get; } = CreateBrush(Color.FromRgb(0x79, 0xAE, 0xFF));

        public static Brush Charging { get; } = CreateBrush(Color.FromRgb(0x57, 0xD1, 0x7A));

        public static Brush Good { get; } = Charging;

        public static Brush Warning { get; } = CreateBrush(Color.FromRgb(0xE3, 0xB3, 0x41));

        public static Brush Danger { get; } = CreateBrush(Color.FromRgb(0xE1, 0x4C, 0x4C));

        public static Brush GetTemperatureBrush(double temperatureCelsius)
        {
            return temperatureCelsius switch
            {
                >= 86 => Danger,
                >= 70 => Warning,
                _ => Normal
            };
        }

        public static Brush GetBatteryBrush(int value, bool isCharging)
        {
            if (isCharging)
            {
                return Charging;
            }

            return value switch
            {
                <= 15 => Danger,
                <= 35 => Warning,
                _ => Good
            };
        }

        public static Brush GetUsageBrush(int value)
        {
            return value switch
            {
                >= 81 => Danger,
                >= 40 => Warning,
                _ => Normal
            };
        }

        private static SolidColorBrush CreateBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class MemoryUsageSampler
    {
        public MemoryUsageSnapshot GetSnapshot()
        {
            var status = new MEMORYSTATUSEX();

            if (!GlobalMemoryStatusEx(status) || status.ullTotalPhys == 0)
            {
                return new MemoryUsageSnapshot(0, 0, 0);
            }

            var totalGigabytes = status.ullTotalPhys / 1024d / 1024d / 1024d;
            var usedGigabytes = (status.ullTotalPhys - status.ullAvailPhys) / 1024d / 1024d / 1024d;

            return new MemoryUsageSnapshot(
                Math.Clamp(status.dwMemoryLoad, 0, 100),
                usedGigabytes,
                totalGigabytes);
        }

        public double GetUsagePercentage()
        {
            var status = new MEMORYSTATUSEX();

            return GlobalMemoryStatusEx(status)
                ? Math.Clamp(status.dwMemoryLoad, 0, 100)
                : 0;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private sealed class MEMORYSTATUSEX
        {
            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }

            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }
    }

    internal readonly record struct MemoryUsageSnapshot(double UsagePercentage, double UsedGigabytes, double TotalGigabytes);

    internal sealed class DiskUsageSampler
    {
        private readonly string _systemDriveRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";

        public DiskUsageSnapshot GetSnapshot()
        {
            try
            {
                var driveInfo = new DriveInfo(_systemDriveRoot);

                if (!driveInfo.IsReady || driveInfo.TotalSize == 0)
                {
                    return new DiskUsageSnapshot(0, 0, 0, "GB");
                }

                var usagePercentage = Math.Clamp((1 - (driveInfo.AvailableFreeSpace / (double)driveInfo.TotalSize)) * 100, 0, 100);
                var totalGigabytes = driveInfo.TotalSize / 1024d / 1024d / 1024d;
                var usedGigabytes = (driveInfo.TotalSize - driveInfo.AvailableFreeSpace) / 1024d / 1024d / 1024d;

                if (totalGigabytes >= 1024)
                {
                    return new DiskUsageSnapshot(
                        usagePercentage,
                        usedGigabytes / 1024d,
                        totalGigabytes / 1024d,
                        "TB");
                }

                return new DiskUsageSnapshot(usagePercentage, usedGigabytes, totalGigabytes, "GB");
            }
            catch
            {
                return new DiskUsageSnapshot(0, 0, 0, "GB");
            }
        }

        public double GetUsedPercentage()
        {
            try
            {
                var driveInfo = new DriveInfo(_systemDriveRoot);

                if (!driveInfo.IsReady || driveInfo.TotalSize == 0)
                {
                    return 0;
                }

                return Math.Clamp((1 - (driveInfo.AvailableFreeSpace / (double)driveInfo.TotalSize)) * 100, 0, 100);
            }
            catch
            {
                return 0;
            }
        }
    }

    internal readonly record struct DiskUsageSnapshot(double UsagePercentage, double UsedCapacity, double TotalCapacity, string Unit);

    internal sealed class BatteryStatusSampler
    {
        public BatteryStatusReading GetReading()
        {
            if (!GetSystemPowerStatus(out var powerStatus))
            {
                return new BatteryStatusReading(false, 0, false, "Battery unavailable");
            }

            var noBattery = (powerStatus.BatteryFlag & 128) == 128 || powerStatus.BatteryLifePercent == 255;

            if (noBattery)
            {
                return new BatteryStatusReading(false, 0, false, "No battery");
            }

            var percentage = Math.Clamp((int)powerStatus.BatteryLifePercent, 0, 100);
            var isCharging = powerStatus.ACLineStatus == 1 && (powerStatus.BatteryFlag & 8) == 8;
            var statusText = isCharging
                ? "Charging"
                : powerStatus.ACLineStatus == 1
                    ? "Plugged in"
                    : "On battery";

            return new BatteryStatusReading(true, percentage, isCharging, statusText);
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }
    }

    internal readonly record struct BatteryStatusReading(bool IsAvailable, double Percentage, bool IsCharging, string StatusText);

    internal sealed class GpuUsageSampler : IDisposable
    {
        private readonly Computer _computer;
        private readonly UpdateVisitor _updateVisitor = new();
        private bool _disposed;

        public GpuUsageSampler()
        {
            // Intel integrated GPUs are only registered when the CPU is also enabled.
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true
            };

            _computer.Open();
        }

        public GpuReading GetReading(GpuDisplayMode mode)
        {
            if (_disposed)
            {
                return GpuReading.Unavailable(mode, GetUnavailableReason(mode, hasGpuHardware: false));
            }

            try
            {
                _computer.Accept(_updateVisitor);

                var gpuHardware = _computer.Hardware
                    .SelectMany(GetGpuHardware)
                    .ToArray();

                if (gpuHardware.Length == 0)
                {
                    return GpuReading.Unavailable(mode, GetUnavailableReason(mode, hasGpuHardware: false));
                }

                var reading = mode switch
                {
                    GpuDisplayMode.Temperature => GetTemperatureReading(gpuHardware),
                    GpuDisplayMode.Memory => GetMemoryReading(gpuHardware),
                    _ => GetLoadReading(gpuHardware)
                };

                return reading ?? GpuReading.Unavailable(mode, GetUnavailableReason(mode, hasGpuHardware: true));
            }
            catch
            {
                return GpuReading.Unavailable(mode, GetUnavailableReason(mode, hasGpuHardware: false));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _computer.Close();
            _disposed = true;
        }

        private static IEnumerable<IHardware> GetGpuHardware(IHardware hardware)
        {
            if (hardware.HardwareType.ToString().StartsWith("Gpu", StringComparison.OrdinalIgnoreCase))
            {
                yield return hardware;
            }

            foreach (var subHardware in hardware.SubHardware)
            {
                foreach (var nestedHardware in GetGpuHardware(subHardware))
                {
                    yield return nestedHardware;
                }
            }
        }

        private static GpuReading? GetLoadReading(IEnumerable<IHardware> hardwareItems)
        {
            var candidate = hardwareItems
                .SelectMany(GetGpuLoadCandidates)
                .OrderByDescending(item => item.Priority)
                .ThenByDescending(item => item.UsagePercentage)
                .FirstOrDefault();

            return candidate is null
                ? null
                : new GpuReading(GpuDisplayMode.Load, candidate.UsagePercentage, candidate.UsagePercentage, candidate.HardwareName);
        }

        private static GpuReading? GetTemperatureReading(IEnumerable<IHardware> hardwareItems)
        {
            var candidate = hardwareItems
                .SelectMany(GetGpuTemperatureCandidates)
                .OrderByDescending(item => item.Priority)
                .ThenByDescending(item => item.Celsius)
                .FirstOrDefault();

            return candidate is null
                ? null
                : new GpuReading(GpuDisplayMode.Temperature, candidate.Celsius, candidate.Celsius, candidate.SensorName);
        }

        private static GpuReading? GetMemoryReading(IEnumerable<IHardware> hardwareItems)
        {
            var loadCandidate = hardwareItems
                .SelectMany(GetGpuMemoryLoadCandidates)
                .OrderByDescending(item => item.Priority)
                .ThenByDescending(item => item.UsagePercentage)
                .FirstOrDefault();

            if (loadCandidate is not null)
            {
                return new GpuReading(GpuDisplayMode.Memory, loadCandidate.UsagePercentage, loadCandidate.UsagePercentage, loadCandidate.HardwareName);
            }

            var dataCandidate = hardwareItems
                .Select(GetGpuMemoryDataCandidate)
                .Where(item => item is not null)
                .Cast<GpuMemoryDataCandidate>()
                .OrderByDescending(item => item.Priority)
                .ThenByDescending(item => item.UsagePercentage)
                .FirstOrDefault();

            if (dataCandidate is null)
            {
                return null;
            }

            return new GpuReading(
                GpuDisplayMode.Memory,
                dataCandidate.UsagePercentage,
                dataCandidate.Used,
                dataCandidate.HardwareName,
                dataCandidate.Total,
                dataCandidate.Unit);
        }

        private static IEnumerable<GpuUsageCandidate> GetGpuLoadCandidates(IHardware hardware)
        {
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Load || !sensor.Value.HasValue)
                {
                    continue;
                }

                var usagePercentage = Math.Clamp(sensor.Value.Value, 0, 100);
                var priority = GetGpuSensorPriority(sensor.Name);

                if (priority <= 0)
                {
                    continue;
                }

                yield return new GpuUsageCandidate(usagePercentage, priority, hardware.Name);
            }
        }

        private static IEnumerable<GpuTemperatureCandidate> GetGpuTemperatureCandidates(IHardware hardware)
        {
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Temperature || !sensor.Value.HasValue)
                {
                    continue;
                }

                var celsius = sensor.Value.Value;

                if (celsius is < 0 or > 150)
                {
                    continue;
                }

                var priority = GetGpuTemperaturePriority(sensor.Name);

                if (priority <= 0)
                {
                    continue;
                }

                yield return new GpuTemperatureCandidate(celsius, priority, sensor.Name);
            }
        }

        private static IEnumerable<GpuUsageCandidate> GetGpuMemoryLoadCandidates(IHardware hardware)
        {
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Load || !sensor.Value.HasValue)
                {
                    continue;
                }

                var priority = GetGpuMemoryLoadPriority(sensor.Name);

                if (priority <= 0)
                {
                    continue;
                }

                yield return new GpuUsageCandidate(Math.Clamp(sensor.Value.Value, 0, 100), priority, hardware.Name);
            }
        }

        private static GpuMemoryDataCandidate? GetGpuMemoryDataCandidate(IHardware hardware)
        {
            float? used = null;
            float? total = null;
            var priority = 0;

            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Data || !sensor.Value.HasValue)
                {
                    continue;
                }

                var normalizedName = sensor.Name.ToLowerInvariant();

                if (!normalizedName.Contains("memory"))
                {
                    continue;
                }

                if (normalizedName.Contains("used") || normalizedName.Contains("dedicated"))
                {
                    used = sensor.Value.Value;
                    priority = Math.Max(priority, 100);
                }
                else if (normalizedName.Contains("total"))
                {
                    total = sensor.Value.Value;
                    priority = Math.Max(priority, 90);
                }
            }

            if (!used.HasValue || !total.HasValue || total <= 0)
            {
                return null;
            }

            var unit = total.Value > 128 ? "GB" : "GB";
            var usedValue = used.Value;
            var totalValue = total.Value;

            if (total.Value > 128)
            {
                usedValue /= 1024f;
                totalValue /= 1024f;
            }

            var usagePercentage = Math.Clamp((usedValue / totalValue) * 100, 0, 100);
            return new GpuMemoryDataCandidate(usedValue, totalValue, usagePercentage, priority, hardware.Name, unit);
        }

        private static int GetGpuSensorPriority(string sensorName)
        {
            var normalizedName = sensorName.ToLowerInvariant();

            if (normalizedName.Contains("core") || normalizedName.Contains("gpu core"))
            {
                return 100;
            }

            if (normalizedName.Contains("d3d") || normalizedName.Contains("graphics"))
            {
                return 80;
            }

            if (normalizedName.Contains("gpu"))
            {
                return 70;
            }

            if (normalizedName.Contains("load"))
            {
                return 50;
            }

            return 0;
        }

        private static int GetGpuTemperaturePriority(string sensorName)
        {
            var normalizedName = sensorName.ToLowerInvariant();

            if (normalizedName.Contains("hot spot") || normalizedName.Contains("hotspot"))
            {
                return 100;
            }

            if (normalizedName.Contains("core") || normalizedName.Contains("gpu"))
            {
                return 90;
            }

            if (normalizedName.Contains("memory"))
            {
                return 70;
            }

            if (normalizedName.Contains("temp"))
            {
                return 50;
            }

            return 0;
        }

        private static int GetGpuMemoryLoadPriority(string sensorName)
        {
            var normalizedName = sensorName.ToLowerInvariant();

            if (normalizedName.Contains("memory controller") || normalizedName.Contains("memory"))
            {
                return 100;
            }

            if (normalizedName.Contains("vram"))
            {
                return 90;
            }

            return 0;
        }

        private static string GetUnavailableReason(GpuDisplayMode mode, bool hasGpuHardware)
        {
            if (!hasGpuHardware)
            {
                return "No GPU";
            }

            return mode switch
            {
                GpuDisplayMode.Temperature => "No temp sensor",
                GpuDisplayMode.Memory => "No VRAM sensor",
                _ => "No load sensor"
            };
        }

        private sealed record GpuUsageCandidate(double UsagePercentage, int Priority, string HardwareName);

        private sealed record GpuTemperatureCandidate(double Celsius, int Priority, string SensorName);

        private sealed record GpuMemoryDataCandidate(double Used, double Total, double UsagePercentage, int Priority, string HardwareName, string Unit);
    }

    internal enum GpuDisplayMode
    {
        Load,
        Temperature,
        Memory
    }

    internal enum DashboardLayoutMode
    {
        Horizontal,
        Vertical,
        ThreeByTwo,
        TwoByThree
    }

    internal readonly record struct GpuReading(
        GpuDisplayMode Mode,
        double GaugePercentage,
        double PrimaryValue,
        string Label,
        double? TotalValue = null,
        string Unit = "%",
        string? UnavailableReason = null)
    {
        public bool IsAvailable => string.IsNullOrWhiteSpace(UnavailableReason);

        public static GpuReading Unavailable(GpuDisplayMode mode, string reason)
        {
            return new GpuReading(mode, 0, 0, string.Empty, null, "%", reason);
        }
    }

    internal sealed class CpuTemperatureSampler : IDisposable
    {
        private readonly Computer _computer;
        private readonly UpdateVisitor _updateVisitor = new();
        private readonly AcpiThermalZoneSampler _acpiSampler = new();
        private bool _disposed;

        public CpuTemperatureSampler()
        {
            _computer = new Computer
            {
                IsCpuEnabled = true
            };

            _computer.Open();
        }

        public TemperatureReading? GetReading()
        {
            if (_disposed)
            {
                return null;
            }

            try
            {
                _computer.Accept(_updateVisitor);

                var temperatureCandidate = _computer.Hardware
                    .SelectMany(GetTemperatureCandidates)
                    .OrderByDescending(candidate => candidate.Priority)
                    .ThenByDescending(candidate => candidate.Value)
                    .FirstOrDefault();

                if (temperatureCandidate is not null)
                {
                    return new TemperatureReading(temperatureCandidate.Value, temperatureCandidate.SensorName);
                }
            }
            catch
            {
                // Fall through to the ACPI fallback.
            }

            var acpiCelsius = _acpiSampler.GetCelsius();

            return acpiCelsius.HasValue
                ? new TemperatureReading(acpiCelsius.Value, "ACPI thermal zone")
                : null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _computer.Close();
            _acpiSampler.Dispose();
            _disposed = true;
        }

        private static IEnumerable<TemperatureCandidate> GetTemperatureCandidates(IHardware hardware)
        {
            var hardwarePriority = hardware.HardwareType switch
            {
                HardwareType.Cpu => 100,
                _ => 0
            };

            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Temperature || !sensor.Value.HasValue)
                {
                    continue;
                }

                var sensorValue = sensor.Value.Value;

                if (sensorValue is < 0 or > 150)
                {
                    continue;
                }

                var priority = hardwarePriority + GetSensorPriority(sensor.Name);

                if (priority <= 0)
                {
                    continue;
                }

                yield return new TemperatureCandidate(sensorValue, priority, sensor.Name);
            }

            foreach (var subHardware in hardware.SubHardware)
            {
                foreach (var candidate in GetTemperatureCandidates(subHardware))
                {
                    yield return candidate;
                }
            }
        }

        private static int GetSensorPriority(string sensorName)
        {
            var normalizedName = sensorName.ToLowerInvariant();

            if (normalizedName.Contains("package") || normalizedName.Contains("cpu"))
            {
                return 50;
            }

            if (normalizedName.Contains("tctl") || normalizedName.Contains("tdie"))
            {
                return 45;
            }

            if (normalizedName.Contains("core max"))
            {
                return 40;
            }

            if (normalizedName.Contains("core") || normalizedName.Contains("ccd"))
            {
                return 30;
            }

            if (normalizedName.Contains("temp"))
            {
                return 10;
            }

            return 0;
        }

        private sealed record TemperatureCandidate(double Value, int Priority, string SensorName);
    }

    internal readonly record struct TemperatureReading(double Celsius, string SensorName);

    internal readonly record struct TemperatureDisplayProfile(double GaugePercentage, string Description, Brush Brush);

    internal sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer)
        {
            computer.Traverse(this);
        }

        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();

            foreach (var subHardware in hardware.SubHardware)
            {
                subHardware.Accept(this);
            }
        }

        public void VisitParameter(IParameter parameter)
        {
        }

        public void VisitSensor(ISensor sensor)
        {
        }
    }

    internal sealed class CpuUsageSampler
    {
        private bool _hasPreviousSample;
        private ulong _previousIdleTime;
        private ulong _previousKernelTime;
        private ulong _previousUserTime;

        public void Prime()
        {
            _hasPreviousSample = CaptureSample(out _previousIdleTime, out _previousKernelTime, out _previousUserTime);
        }

        public double GetNextValue()
        {
            if (!CaptureSample(out var idleTime, out var kernelTime, out var userTime))
            {
                return 0;
            }

            if (!_hasPreviousSample)
            {
                _previousIdleTime = idleTime;
                _previousKernelTime = kernelTime;
                _previousUserTime = userTime;
                _hasPreviousSample = true;
                return 0;
            }

            var idleDelta = idleTime - _previousIdleTime;
            var kernelDelta = kernelTime - _previousKernelTime;
            var userDelta = userTime - _previousUserTime;
            var totalDelta = kernelDelta + userDelta;

            _previousIdleTime = idleTime;
            _previousKernelTime = kernelTime;
            _previousUserTime = userTime;

            if (totalDelta == 0)
            {
                return 0;
            }

            return Math.Clamp((1 - (idleDelta / (double)totalDelta)) * 100, 0, 100);
        }

        private static bool CaptureSample(out ulong idleTime, out ulong kernelTime, out ulong userTime)
        {
            if (!GetSystemTimes(out var idleFileTime, out var kernelFileTime, out var userFileTime))
            {
                idleTime = 0;
                kernelTime = 0;
                userTime = 0;
                return false;
            }

            idleTime = ConvertToUInt64(idleFileTime);
            kernelTime = ConvertToUInt64(kernelFileTime);
            userTime = ConvertToUInt64(userFileTime);
            return true;
        }

        private static ulong ConvertToUInt64(FILETIME fileTime)
        {
            return ((ulong)fileTime.dwHighDateTime << 32) | fileTime.dwLowDateTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }
    }
}