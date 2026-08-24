namespace BrazMarkdown;

internal static class WindowManager
{
    public static readonly List<MainWindow> OpenWindows = new();

    public static void Register(MainWindow window) => OpenWindows.Add(window);

    public static void Unregister(MainWindow window) => OpenWindows.Remove(window);

    public static MainWindow CreateWindow(string? filePath = null)
    {
        var window = new MainWindow(filePath);
        window.Show();
        return window;
    }
}
