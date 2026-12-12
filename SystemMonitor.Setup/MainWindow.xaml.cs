using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace SystemMonitor.Setup;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const string LicenseResourceName = "SystemMonitor.Setup.Assets.LICENSE.txt";
    private const string PayloadResourceName = "SystemMonitor.Setup.Payload.app.zip";
    private const string PawnIoInstallerResourceName = "SystemMonitor.Setup.Payload.PawnIO_setup.exe";
    private const string ProductName = "PC System Monitor";
    private const string PublisherName = "PC System Monitor";
    private const string SetupExecutableName = "Setup.exe";
    private const string UninstallRegistryKeyName = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PCSystemMonitor";

    private bool _acceptLicense;
    private string _aboutText = string.Empty;
    private string _completionDetails = string.Empty;
    private string _completionText = string.Empty;
    private InstallerPage _currentPage = InstallerPage.Welcome;
    private string _finishTitle = "Setup complete";
    private readonly bool _isUninstallMode;
    private bool _installationSucceeded;
    private string _installDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        ProductName);
    private string _licenseText = string.Empty;
    private string? _pendingCleanupScriptPath;
    private double _progressValue;
    private string _progressTitle = "Installing";
    private bool _runAfterInstall = true;
    private string _statusText = "Preparing setup...";
    private string _welcomeMessage = string.Empty;
    private string _welcomeTitle = string.Empty;

    public MainWindow()
    {
        InitializeComponent();

        _isUninstallMode = Environment.GetCommandLineArgs().Any(arg =>
            string.Equals(arg, "/uninstall", StringComparison.OrdinalIgnoreCase)
            || string.Equals(arg, "-uninstall", StringComparison.OrdinalIgnoreCase));

        if (_isUninstallMode)
        {
            _installDirectory = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            _runAfterInstall = false;
            Title = $"{ProductName} Uninstall";
        }

        CreateDesktopShortcut = true;
        CreateStartMenuShortcut = true;
        AboutText = BuildAboutText();
        LicenseText = LoadLicenseText();

        ConfigureModeText();

        DataContext = this;
        RefreshWizard();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool AcceptLicense
    {
        get => _acceptLicense;
        set
        {
            if (_acceptLicense == value)
            {
                return;
            }

            _acceptLicense = value;
            OnPropertyChanged();

            if (_currentPage == InstallerPage.License)
            {
                NextButton.IsEnabled = value;
            }
        }
    }

    public string AboutText
    {
        get => _aboutText;
        private set
        {
            if (_aboutText == value)
            {
                return;
            }

            _aboutText = value;
            OnPropertyChanged();
        }
    }

    public string VersionText => $"Version {GetProductVersion()}";
    public string CompletionDetails
    {
        get => _completionDetails;
        private set
        {
            if (_completionDetails == value)
            {
                return;
            }

            _completionDetails = value;
            OnPropertyChanged();
        }
    }

    public string CompletionText
    {
        get => _completionText;
        private set
        {
            if (_completionText == value)
            {
                return;
            }

            _completionText = value;
            OnPropertyChanged();
        }
    }

    public bool CreateDesktopShortcut { get; set; }

    public bool CreateStartMenuShortcut { get; set; }

    public string FinishTitle
    {
        get => _finishTitle;
        private set
        {
            if (_finishTitle == value)
            {
                return;
            }

            _finishTitle = value;
            OnPropertyChanged();
        }
    }

    public string InstallDirectory
    {
        get => _installDirectory;
        set
        {
            if (_installDirectory == value)
            {
                return;
            }

            _installDirectory = value;
            OnPropertyChanged();
        }
    }

    public bool InstallationSucceeded
    {
        get => _installationSucceeded;
        private set
        {
            if (_installationSucceeded == value)
            {
                return;
            }

            _installationSucceeded = value;
            OnPropertyChanged();
        }
    }

    public string LicenseText
    {
        get => _licenseText;
        private set
        {
            if (_licenseText == value)
            {
                return;
            }

            _licenseText = value;
            OnPropertyChanged();
        }
    }

    public bool PinToTaskbar { get; set; }

    public double ProgressValue
    {
        get => _progressValue;
        set
        {
            if (Math.Abs(_progressValue - value) < 0.1)
            {
                return;
            }

            _progressValue = value;
            OnPropertyChanged();
        }
    }

    public string ProgressTitle
    {
        get => _progressTitle;
        private set
        {
            if (_progressTitle == value)
            {
                return;
            }

            _progressTitle = value;
            OnPropertyChanged();
        }
    }

    public bool RunAfterInstall
    {
        get => _runAfterInstall;
        set
        {
            if (_runAfterInstall == value)
            {
                return;
            }

            _runAfterInstall = value;
            OnPropertyChanged();
        }
    }

    public Visibility RunAfterInstallVisibility => _isUninstallMode ? Visibility.Collapsed : Visibility.Visible;

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText == value)
            {
                return;
            }

            _statusText = value;
            OnPropertyChanged();
        }
    }

    public string WelcomeMessage
    {
        get => _welcomeMessage;
        private set
        {
            if (_welcomeMessage == value)
            {
                return;
            }

            _welcomeMessage = value;
            OnPropertyChanged();
        }
    }

    public string WelcomeTitle
    {
        get => _welcomeTitle;
        private set
        {
            if (_welcomeTitle == value)
            {
                return;
            }

            _welcomeTitle = value;
            OnPropertyChanged();
        }
    }

    private string CurrentSetupPath => Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? SetupExecutableName;

    private string InstalledExecutablePath => Path.Combine(InstallDirectory, "SystemMonitor.exe");

    private string InstalledSetupPath => Path.Combine(InstallDirectory, SetupExecutableName);

    private string StartMenuFolderPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName);

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode)
        {
            return;
        }

        switch (_currentPage)
        {
            case InstallerPage.License:
                _currentPage = InstallerPage.Welcome;
                break;
            case InstallerPage.Options:
                _currentPage = InstallerPage.License;
                break;
            default:
                return;
        }

        RefreshWizard();
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new Forms.FolderBrowserDialog
        {
            Description = $"Choose where to install {ProductName}.",
            SelectedPath = InstallDirectory,
            ShowNewFolderButton = true
        };

        if (dialog.ShowDialog() == Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            InstallDirectory = dialog.SelectedPath;
        }
    }

    private void FinishButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode && InstallationSucceeded && !string.IsNullOrWhiteSpace(_pendingCleanupScriptPath))
        {
            LaunchCleanupScript(_pendingCleanupScriptPath!);
        }

        if (!_isUninstallMode && InstallationSucceeded && RunAfterInstall && File.Exists(InstalledExecutablePath))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = InstalledExecutablePath,
                    WorkingDirectory = Path.GetDirectoryName(InstalledExecutablePath),
                    UseShellExecute = true
                });
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // User cancelled the UAC elevation prompt; ignore and finish setup.
            }
        }

        Close();
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(InstallDirectory))
        {
            System.Windows.MessageBox.Show(this, "Choose an install location first.", "Setup", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _currentPage = InstallerPage.Progress;
        ProgressTitle = "Installing";
        RefreshWizard();

        var progress = new Progress<InstallerProgress>(update =>
        {
            ProgressValue = update.Percent;
            StatusText = update.Status;
        });

        try
        {
            var result = await Task.Run(() => InstallApplication(progress));
            InstallationSucceeded = true;
            FinishTitle = "Setup complete";
            CompletionText = $"{ProductName} was installed successfully.";
            CompletionDetails = result;
        }
        catch (Exception ex)
        {
            InstallationSucceeded = false;
            FinishTitle = "Setup stopped";
            CompletionText = "Setup could not finish the installation.";
            CompletionDetails = ex.Message;
        }

        _currentPage = InstallerPage.Finish;
        RefreshWizard();
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode)
        {
            BeginUninstall();
            return;
        }

        switch (_currentPage)
        {
            case InstallerPage.Welcome:
                _currentPage = InstallerPage.License;
                break;
            case InstallerPage.License:
                if (!AcceptLicense)
                {
                    return;
                }

                _currentPage = InstallerPage.Options;
                break;
            default:
                return;
        }

        RefreshWizard();
    }

    private void BeginUninstall()
    {
        _currentPage = InstallerPage.Progress;
        ProgressTitle = "Uninstalling";
        RefreshWizard();

        var progress = new Progress<InstallerProgress>(update =>
        {
            ProgressValue = update.Percent;
            StatusText = update.Status;
        });

        Task.Run(() => UninstallApplication(progress)).ContinueWith(task =>
        {
            if (task.IsFaulted)
            {
                InstallationSucceeded = false;
                FinishTitle = "Uninstall stopped";
                CompletionText = $"{ProductName} could not be removed.";
                CompletionDetails = task.Exception?.GetBaseException().Message ?? "Unknown error.";
            }
            else
            {
                InstallationSucceeded = true;
                FinishTitle = "Uninstall complete";
                CompletionText = $"{ProductName} is ready to be removed from this computer.";
                CompletionDetails = task.Result;
            }

            _currentPage = InstallerPage.Finish;
            RefreshWizard();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void ConfigureModeText()
    {
        if (_isUninstallMode)
        {
            WelcomeTitle = $"Remove {ProductName}";
            WelcomeMessage = "This wizard removes PC System Monitor from your computer, deletes the shortcuts that setup created, and unregisters the app from Apps & Features. Click Uninstall to continue.";
            CompletionText = $"{ProductName} is ready to be removed.";
            CompletionDetails = "Click Uninstall to begin removal.";
            return;
        }

        WelcomeTitle = $"Welcome to {ProductName} Setup";
        WelcomeMessage = "This wizard installs PC System Monitor on your computer. Continue to review the license information, choose where the app will be installed, and decide which shortcuts setup should create.";
        CompletionText = $"{ProductName} is ready to install.";
        CompletionDetails = "Click Install to continue.";
    }

    private static string BuildAboutText()
    {
        return $"{ProductName} Setup\nVersion: {GetProductVersion()}\nPublisher: {PublisherName}\n\nPC System Monitor installs a compact Windows dashboard that surfaces CPU, memory, disk, GPU, battery, and temperature telemetry in a customizable circular-dial interface.";
    }

    private static string GetProductVersion()
    {
        return Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
            ?? "1.0.0.0";
    }

    private string InstallApplication(IProgress<InstallerProgress> progress)
    {
        EnsureMonitorNotRunning();

        progress.Report(new InstallerProgress(0, "Reading installation package..."));

        using var payloadStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
        if (payloadStream is null)
        {
            throw new InvalidOperationException("The setup package does not contain the application payload. Rebuild the installer with build-installer.ps1.");
        }

        Directory.CreateDirectory(InstallDirectory);

        using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
        var fileEntries = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)).ToArray();

        for (var index = 0; index < fileEntries.Length; index++)
        {
            var entry = fileEntries[index];
            var destinationPath = Path.Combine(InstallDirectory, entry.FullName);
            var destinationDirectory = Path.GetDirectoryName(destinationPath);

            if (!string.IsNullOrWhiteSpace(destinationDirectory))
            {
                Directory.CreateDirectory(destinationDirectory);
            }

            progress.Report(new InstallerProgress((index + 1) / (double)Math.Max(fileEntries.Length, 1) * 55, $"Copying {entry.Name}..."));

            using var source = entry.Open();
            using var destination = File.Create(destinationPath);
            source.CopyTo(destination);
        }

        progress.Report(new InstallerProgress(62, "Installing setup support files..."));
        if (!string.Equals(Path.GetFullPath(CurrentSetupPath), Path.GetFullPath(InstalledSetupPath), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(CurrentSetupPath, InstalledSetupPath, overwrite: true);
        }

        progress.Report(new InstallerProgress(64, "Preparing sensor driver..."));
        var pawnIoStatus = InstallPawnIoDriver(progress);

        progress.Report(new InstallerProgress(72, "Creating shortcuts..."));
        CreateShortcuts();

        progress.Report(new InstallerProgress(84, "Registering uninstall support..."));
        RegisterUninstallEntry();

        var details = "Desktop and Start menu options were applied.";

        if (PinToTaskbar)
        {
            progress.Report(new InstallerProgress(93, "Trying to pin the app to the taskbar..."));
            if (TryPinToTaskbar(InstalledExecutablePath))
            {
                details = "Shortcuts were created and Windows accepted the taskbar pin request.";
            }
            else
            {
                details = "The app was installed, but Windows did not allow automatic taskbar pinning. You can still pin it manually after launch.";
            }
        }

        if (!string.IsNullOrEmpty(pawnIoStatus))
        {
            details = $"{details} {pawnIoStatus}";
        }

        progress.Report(new InstallerProgress(100, "Installation complete."));
        return details;
    }

    private static bool IsPawnIoInstalled()
    {
        const string uninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var subKey = baseKey.OpenSubKey(uninstallSubKey);
                if (subKey?.GetValue("DisplayVersion") is string version && Version.TryParse(version, out _))
                {
                    return true;
                }
            }
            catch
            {
                // Ignore registry access issues and fall through to the next view.
            }
        }

        return false;
    }

    private string InstallPawnIoDriver(IProgress<InstallerProgress> progress)
    {
        if (IsPawnIoInstalled())
        {
            return "PawnIO sensor driver was already present.";
        }

        using var installerStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PawnIoInstallerResourceName);
        if (installerStream is null)
        {
            return "The PawnIO sensor driver was not bundled with setup, so CPU temperature may be unavailable until it is installed.";
        }

        var installerPath = Path.Combine(Path.GetTempPath(), $"PawnIO_setup-{Guid.NewGuid():N}.exe");

        try
        {
            using (var fileStream = File.Create(installerPath))
            {
                installerStream.CopyTo(fileStream);
            }

            progress.Report(new InstallerProgress(66, "Installing PawnIO sensor driver..."));

            // Setup runs per-user, but installing the kernel driver needs elevation, so ask for it here.
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = "-install -silent",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });

            if (process is null)
            {
                return "The PawnIO sensor driver installer could not be started, so CPU temperature may be unavailable.";
            }

            if (!process.WaitForExit(120000))
            {
                return "The PawnIO sensor driver installation timed out, so CPU temperature may be unavailable.";
            }

            // 0 = installed, 3010 = installed but a restart is required to finish.
            return process.ExitCode switch
            {
                0 => "The PawnIO sensor driver was installed for CPU temperature access.",
                3010 => "The PawnIO sensor driver was installed; restart Windows to finish enabling CPU temperature access.",
                _ => $"The PawnIO sensor driver installer reported code {process.ExitCode}, so CPU temperature may be unavailable."
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return "The PawnIO sensor driver was skipped because the elevation prompt was declined; CPU temperature may be unavailable until it is installed.";
        }
        catch (Exception ex)
        {
            return $"The PawnIO sensor driver was skipped ({ex.Message}), so CPU temperature may be unavailable.";
        }
        finally
        {
            DeleteIfExists(installerPath);
        }
    }

    private string LoadLicenseText()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LicenseResourceName);
        if (stream is null)
        {
            return "License information is unavailable in this build.";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void RegisterUninstallEntry()
    {
        using var uninstallKey = Registry.CurrentUser.CreateSubKey(UninstallRegistryKeyName);
        if (uninstallKey is null)
        {
            throw new InvalidOperationException("The uninstall registry entry could not be created.");
        }

        var version = FileVersionInfo.GetVersionInfo(InstalledExecutablePath).ProductVersion ?? "1.0.0.0";
        var uninstallCommand = $"\"{InstalledSetupPath}\" /uninstall";

        uninstallKey.SetValue("DisplayName", ProductName);
        uninstallKey.SetValue("Publisher", PublisherName);
        uninstallKey.SetValue("DisplayVersion", version);
        uninstallKey.SetValue("InstallLocation", InstallDirectory);
        uninstallKey.SetValue("DisplayIcon", InstalledExecutablePath);
        uninstallKey.SetValue("UninstallString", uninstallCommand);
        uninstallKey.SetValue("QuietUninstallString", uninstallCommand);
        uninstallKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
        uninstallKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private string UninstallApplication(IProgress<InstallerProgress> progress)
    {
        EnsureMonitorNotRunning();

        progress.Report(new InstallerProgress(10, "Removing shortcuts..."));
        RemoveShortcuts();

        progress.Report(new InstallerProgress(35, "Removing uninstall registration..."));
        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryKeyName, throwOnMissingSubKey: false);

        progress.Report(new InstallerProgress(55, "Preparing file cleanup..."));
        _pendingCleanupScriptPath = CreateCleanupScript();

        progress.Report(new InstallerProgress(80, "Ready to remove application files after setup closes..."));
        progress.Report(new InstallerProgress(100, "Uninstall is ready to finish."));

        return "Click Finish to close setup and complete file removal. If the app is pinned to the taskbar, Windows may keep the pin until you remove it manually.";
    }

    private void CreateShortcuts()
    {
        var desktopPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{ProductName}.lnk");

        if (CreateDesktopShortcut)
        {
            CreateShortcut(desktopPath, InstalledExecutablePath, ProductName);
        }
        else
        {
            DeleteIfExists(desktopPath);
        }

        if (!CreateStartMenuShortcut)
        {
            DeleteIfExists(Path.Combine(StartMenuFolderPath, $"{ProductName}.lnk"));
            DeleteIfExists(Path.Combine(StartMenuFolderPath, $"Uninstall {ProductName}.lnk"));

            if (Directory.Exists(StartMenuFolderPath) && !Directory.EnumerateFileSystemEntries(StartMenuFolderPath).Any())
            {
                Directory.Delete(StartMenuFolderPath, recursive: false);
            }

            return;
        }

        Directory.CreateDirectory(StartMenuFolderPath);
        CreateShortcut(Path.Combine(StartMenuFolderPath, $"{ProductName}.lnk"), InstalledExecutablePath, ProductName);
        CreateShortcut(Path.Combine(StartMenuFolderPath, $"Uninstall {ProductName}.lnk"), InstalledSetupPath, $"Uninstall {ProductName}", "/uninstall");
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string description, string arguments = "")
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host is not available.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);

        try
        {
            shortcut.TargetPath = targetPath;
            shortcut.Arguments = arguments;
            shortcut.Description = description;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath);
            shortcut.IconLocation = targetPath;
            shortcut.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shell);
        }
    }

    private string CreateCleanupScript()
    {
        var cleanupScriptPath = Path.Combine(Path.GetTempPath(), $"PCSM-Uninstall-{Guid.NewGuid():N}.cmd");
        var currentProcessId = Environment.ProcessId;
        var script = $"@echo off{Environment.NewLine}"
            + $":waitloop{Environment.NewLine}"
            + $"tasklist /FI \"PID eq {currentProcessId}\" 2>NUL | find /I \"{currentProcessId}\" >NUL{Environment.NewLine}"
            + $"if not errorlevel 1 ({Environment.NewLine}"
            + $"  timeout /t 1 /nobreak >NUL{Environment.NewLine}"
            + $"  goto waitloop{Environment.NewLine}"
            + $"){Environment.NewLine}"
            + $"del /f /q \"{InstalledSetupPath}\" >NUL 2>NUL{Environment.NewLine}"
            + $"rmdir /s /q \"{InstallDirectory}\" >NUL 2>NUL{Environment.NewLine}"
            + $"del /f /q \"%~f0\" >NUL 2>NUL{Environment.NewLine}";

        File.WriteAllText(cleanupScriptPath, script);
        return cleanupScriptPath;
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private void EnsureMonitorNotRunning()
    {
        var expectedPath = Path.GetFullPath(InstalledExecutablePath);

        foreach (var process in Process.GetProcessesByName("SystemMonitor"))
        {
            try
            {
                // The app runs elevated, so Process.MainModule is denied for a non-elevated setup.
                // QueryFullProcessImageName with limited access works for elevated processes too.
                var processPath = TryGetProcessImagePath(process.Id);
                if (processPath is null || string.Equals(processPath, expectedPath, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Please close {ProductName} before continuing.");
                }
            }
            finally
            {
                process.Dispose();
            }
        }
    }

    private static string? TryGetProcessImagePath(int processId)
    {
        const uint ProcessQueryLimitedInformation = 0x1000;

        var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = new System.Text.StringBuilder(1024);
            var size = buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref size)
                ? Path.GetFullPath(buffer.ToString())
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, System.Text.StringBuilder exeName, ref int size);

    private static void LaunchCleanupScript(string cleanupScriptPath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{cleanupScriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    private void RefreshWizard()
    {
        WelcomePage.Visibility = _currentPage == InstallerPage.Welcome ? Visibility.Visible : Visibility.Collapsed;
        LicensePage.Visibility = !_isUninstallMode && _currentPage == InstallerPage.License ? Visibility.Visible : Visibility.Collapsed;
        OptionsPage.Visibility = !_isUninstallMode && _currentPage == InstallerPage.Options ? Visibility.Visible : Visibility.Collapsed;
        ProgressPage.Visibility = _currentPage == InstallerPage.Progress ? Visibility.Visible : Visibility.Collapsed;
        FinishPage.Visibility = _currentPage == InstallerPage.Finish ? Visibility.Visible : Visibility.Collapsed;

        BackButton.Visibility = !_isUninstallMode && (_currentPage == InstallerPage.License || _currentPage == InstallerPage.Options)
            ? Visibility.Visible
            : Visibility.Collapsed;

        NextButton.Visibility = _currentPage == InstallerPage.Welcome || (!_isUninstallMode && _currentPage == InstallerPage.License)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NextButton.Content = _isUninstallMode ? "Uninstall" : "Next";
        NextButton.IsEnabled = _currentPage != InstallerPage.License || AcceptLicense;

        InstallButton.Visibility = !_isUninstallMode && _currentPage == InstallerPage.Options ? Visibility.Visible : Visibility.Collapsed;
        FinishButton.Visibility = _currentPage == InstallerPage.Finish ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RemoveShortcuts()
    {
        DeleteIfExists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{ProductName}.lnk"));
        DeleteIfExists(Path.Combine(StartMenuFolderPath, $"{ProductName}.lnk"));
        DeleteIfExists(Path.Combine(StartMenuFolderPath, $"Uninstall {ProductName}.lnk"));

        if (Directory.Exists(StartMenuFolderPath) && !Directory.EnumerateFileSystemEntries(StartMenuFolderPath).Any())
        {
            Directory.Delete(StartMenuFolderPath, recursive: false);
        }
    }

    private static bool TryPinToTaskbar(string executablePath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null)
            {
                return false;
            }

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic folder = shell.Namespace(Path.GetDirectoryName(executablePath));
            if (folder is null)
            {
                return false;
            }

            dynamic item = folder.ParseName(Path.GetFileName(executablePath));
            if (item is null)
            {
                return false;
            }

            foreach (dynamic verb in item.Verbs())
            {
                var name = ((string)verb.Name).Replace("&", string.Empty).Trim().ToLowerInvariant();
                if (name.Contains("taskbar") && name.Contains("pin"))
                {
                    verb.DoIt();
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private readonly record struct InstallerProgress(double Percent, string Status);

    private enum InstallerPage
    {
        Welcome,
        License,
        Options,
        Progress,
        Finish
    }
}
