using System.Reflection;
using System.Windows;

namespace SystemMonitor
{
    /// <summary>
    /// Interaction logic for AboutWindow.xaml
    /// </summary>
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();

            var version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                ?? "1.0.0.0";
            VersionTextBlock.Text = $"Version {version}";
        }

        private void OkButton_Click(object sender, RoutedEventArgs e) 
        {
            Close();
        }
    }
}
