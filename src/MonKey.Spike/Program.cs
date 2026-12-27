using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace MonKey.Spike;

internal static class Program
{
    /// <summary>
    /// Argomento facoltativo: indice dello schermo su cui aprire la tastiera (0, 1, ...), e niente procedura del
    /// primo avvio. Senza argomento: al primo avvio la procedura (schermo, tocco, voce), poi lo schermo scelto lì.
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
            // Lingua dell'interfaccia finché l'utente non ne sceglie una: quella del setup, o di Windows.
            var language = new Native.WindowsInstallation().Language ?? Localization.Strings.SystemLanguage();
            var settings = Settings.Load(Settings.DefaultPath, language);
            int? screen = desktop.Args is { Length: > 0 } a && int.TryParse(a[0], out var n) ? n : null;
            if (screen == null && !settings.FirstRunDone)
            {
                // Primo avvio: prima schermo e tocco, ognuno con le sue finestre; poi la tastiera con voce e fine.
                new FirstRun.ScreenSetup(settings, _ =>
                {
                    var keyboard = new KeyboardWindow(settings, null, firstRun: true);
                    desktop.MainWindow = keyboard;
                    keyboard.Show();
                }).Start();
            }
            else
                desktop.MainWindow = new KeyboardWindow(settings, screen);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
