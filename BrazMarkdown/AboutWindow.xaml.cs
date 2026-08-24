using System.IO;
using System.Reflection;
using System.Windows;

namespace BrazMarkdown;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Versão {version?.ToString(3) ?? "1.0.0"}";

        var exePath = Environment.ProcessPath;
        var buildDate = !string.IsNullOrEmpty(exePath) && File.Exists(exePath)
            ? File.GetLastWriteTime(exePath)
            : DateTime.Now;
        DateText.Text = $"Data: {buildDate:dd/MM/yyyy}";
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Close();
}
