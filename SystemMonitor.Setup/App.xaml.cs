using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace SystemMonitor.Setup;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ReportException(e.Exception, "Dispatcher");
        e.Handled = true;
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            ReportException(ex, "AppDomain");
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        ReportException(e.Exception, "Task");
        e.SetObserved();
    }

    private static void ReportException(Exception ex, string source)
    {
        try
        {
            var logPath = Path.Combine(Path.GetTempPath(), "PCSystemMonitorSetup-crash.log");
            var sb = new StringBuilder();
            sb.AppendLine($"[{DateTime.Now:O}] Source: {source}");
            sb.AppendLine(ex.ToString());
            sb.AppendLine();
            File.AppendAllText(logPath, sb.ToString());
            System.Windows.MessageBox.Show(
                $"PC System Monitor Setup encountered an error:\n\n{ex.Message}\n\nDetails written to:\n{logPath}",
                "PC System Monitor Setup",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            // Suppress secondary failures while reporting.
        }
    }
}
