using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace MonKey.Spike;

internal static class Program
{
    /// <summary>
    /// Argomento facoltativo: indice dello schermo su cui aprire la tastiera (0, 1, ...).
    /// Senza argomento usa il primo schermo che non è il principale.
    /// </summary>
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);
}

internal sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            int? screen = desktop.Args is { Length: > 0 } a && int.TryParse(a[0], out var n) ? n : null;
            desktop.MainWindow = new KeyboardWindow(screen);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
