using System.Diagnostics;
using System.Management;

namespace SystemMonitor
{
    /// <summary>
    /// Fallback CPU temperature source based on the ACPI thermal zones Windows exposes.
    /// Used when LibreHardwareMonitor cannot read the CPU sensors (for example on laptops where the
    /// PawnIO driver is blocked or the CPU model is not supported).
    /// </summary>
    internal sealed class AcpiThermalZoneSampler : IDisposable
    {
        private const string CounterCategory = "Thermal Zone Information";
        private const string CounterName = "Temperature";

        private List<PerformanceCounter>? _counters;
        private bool _countersInitialized;
        private bool _disposed;

        public double? GetCelsius()
        {
            if (_disposed)
            {
                return null;
            }

            return GetFromPerformanceCounters() ?? GetFromWmi();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_counters is not null)
            {
                foreach (var counter in _counters)
                {
                    counter.Dispose();
                }

                _counters = null;
            }
        }

        private double? GetFromPerformanceCounters()
        {
            try
            {
                if (!_countersInitialized)
                {
                    _countersInitialized = true;
                    _counters = [];

                    if (PerformanceCounterCategory.Exists(CounterCategory))
                    {
                        var category = new PerformanceCounterCategory(CounterCategory);

                        foreach (var instance in category.GetInstanceNames())
                        {
                            _counters.Add(new PerformanceCounter(CounterCategory, CounterName, instance, readOnly: true));
                        }
                    }
                }

                double? best = null;

                foreach (var counter in _counters!)
                {
                    // The counter reports Kelvin.
                    var celsius = counter.NextValue() - 273.15;

                    if (IsPlausible(celsius) && (best is null || celsius > best))
                    {
                        best = celsius;
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static double? GetFromWmi()
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");

                double? best = null;

                foreach (var item in searcher.Get())
                {
                    using (item)
                    {
                        // The value is reported in tenths of a Kelvin.
                        var celsius = Convert.ToDouble(item["CurrentTemperature"]) / 10.0 - 273.15;

                        if (IsPlausible(celsius) && (best is null || celsius > best))
                        {
                            best = celsius;
                        }
                    }
                }

                return best;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsPlausible(double celsius)
        {
            return celsius is > 0 and < 150;
        }
    }
}
