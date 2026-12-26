using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.Input;
using MonKey.Spike.Keyboard;
using MonKey.Spike.Native;
using MonKey.Spike.Prediction;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike;

/// <summary>
/// Finestra della tastiera: a tutto schermo sul monitor touch, sempre in primo piano
/// e soprattutto MAI attiva, così i tasti arrivano all'applicazione sull'altro schermo.
/// </summary>
internal sealed class KeyboardWindow : Window
{
    private readonly WindowsInputInjector injector = new();
    private const string PredictionLanguage = "it";   // dizionario Dictionaries/it.tsv
    private const double StatusFontSize = 12;   // diagnostica in piccolo: serve solo nel prototipo
    private readonly TextBlock status = new()
    {
        FontSize = StatusFontSize,
        Foreground = Brushes.Gray,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
    private readonly DispatcherTimer statusTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private IntPtr lastForeground;        // per azzerare i suggerimenti quando cambia la finestra attiva
    private readonly SplashView splash = new();
    private readonly Panel root = new();   // tastiera, e sopra di essa splash e conferma di chiusura
    private IntPtr hwnd;
    private SubclassProc? subclassProc;   // tenuto in un campo: il GC non deve raccoglierlo
    private readonly CursorOverlay overlay = new();
    private readonly VirtualCursor cursor;
    private readonly KeyboardController keys;
    private readonly Settings settings = Settings.Load(Settings.DefaultPath);   // opzioni dell'utente
    private PixelRect appScreen;          // lo schermo delle applicazioni (non quello della tastiera)

    public KeyboardWindow(int? screenIndex)
    {
        Title = "MonKey";
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));

        cursor = new VirtualCursor(() => hwnd, overlay.MoveTo);
        // Le parole apprese restano sul PC dell'utente, in un file di testo locale.
        var learned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MonKey", "prediction.txt");
        keys = new KeyboardController(injector, cursor, new KeyboardState(),
            new NGramPredictor(
                FrequencyDictionary.Load(FrequencyDictionary.PathFor(PredictionLanguage)),
                NGramDictionary.Load(NGramDictionary.PathFor(PredictionLanguage)),
                BlockedWords.Load(BlockedWords.PathFor(PredictionLanguage)),
                Corrections.Load(Corrections.PathFor(PredictionLanguage)),
                learned));
        cursor.Applied += keys.ResetTyping;   // un clic sposta il cursore di testo
        PlaceOnScreen(screenIndex);
        Content = BuildLayout();

        // Ultimo anello della catena di eventi: ogni tocco risulta gestito, così Avalonia
        // non lo passa a DefWindowProc e Windows non lo trasforma in mouse (che sposterebbe il cursore).
        AddHandler(PointerPressedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);

        Opened += (_, _) =>
        {
            MakeNonActivating();
            WindowState = WindowState.FullScreen;

            // Il cursore virtuale parte al centro dello schermo delle applicazioni.
            cursor.Reset(new POINT { X = appScreen.Center.X, Y = appScreen.Center.Y });
            overlay.Show();
            statusTimer.Start();
            splash.Start();
        };
        Closed += (_, _) =>
        {
            keys.SavePrediction();
            overlay.Close();
        };
        statusTimer.Tick += (_, _) =>
        {
            // Cambio di finestra attiva: il testo dove si scrive è un altro, i suggerimenti ripartono.
            var foreground = GetForegroundWindow();
            if (foreground != lastForeground && foreground != hwnd)
            {
                lastForeground = foreground;
                keys.ResetTyping();
            }

            status.Text = $"{ForegroundInfo.Describe(hwnd)}\n"
                        + $"Mouse dal tocco: {promotedMouseMessages} · Virtuale: {cursor.Position.X},{cursor.Position.Y}\n"
                        + $"Mod: {keys.State.DescribeModifiers()}";
        };
    }

    private int promotedMouseMessages;   // diagnostica: deve restare a 0

    private static void SwallowTouch(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse) e.Handled = true;
    }

    private void PlaceOnScreen(int? screenIndex)
    {
        var all = Screens.All;
        var target = screenIndex is int i && i >= 0 && i < all.Count
            ? all[i]
            : all.FirstOrDefault(s => !s.IsPrimary) ?? all[0];
        appScreen = (all.FirstOrDefault(s => s.Bounds != target.Bounds) ?? target).Bounds;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = target.Bounds.Position + new PixelPoint(40, 40);
        Width = 1000;
        Height = 700;
    }

    /// <summary>
    /// WS_EX_NOACTIVATE impedisce l'attivazione al clic; in più rispondiamo "non attivare"
    /// sia ai clic del mouse (WM_MOUSEACTIVATE) sia ai tocchi (WM_POINTERACTIVATE).
    /// </summary>
    private void MakeNonActivating()
    {
        hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero) return;

        var ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST));

        subclassProc = (h, msg, w, l, _, _) =>
        {
            if (msg is WM_MOUSEMOVE or WM_LBUTTONDOWN or WM_LBUTTONUP
                && (GetMessageExtraInfo().ToInt64() & SIGNATURE_MASK) == MI_WP_SIGNATURE)
                promotedMouseMessages++;

            return msg switch
            {
                WM_MOUSEACTIVATE => new IntPtr(MA_NOACTIVATE),
                WM_POINTERACTIVATE => new IntPtr(PA_NOACTIVATE),
                _ => DefSubclassProc(h, msg, w, l),
            };
        };
        SetWindowSubclass(hwnd, subclassProc, (UIntPtr)1, UIntPtr.Zero);
    }

    private Control BuildLayout()
    {
        // Tutto lo schermo è la tastiera. La barra in alto la disegna la tastiera stessa:
        // suggerimenti sulle colonne 1-6, qui la diagnostica e Chiudi per le colonne 7-8.
        // Il touchpad lo mostra la tastiera (pressione prolungata su ⇄).
        var exit = new Button
        {
            Content = "Chiudi",
            FontSize = 16,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        exit.Click += (_, _) => AskToClose();

        var statusArea = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(6) };
        Grid.SetColumn(exit, 1);
        statusArea.Children.Add(status);
        statusArea.Children.Add(exit);

        var touchpad = new TouchpadArea(injector, cursor);
        var keyboard = new KeyboardView(keys, settings, touchpad, statusArea) { Margin = new Thickness(6) };

        // La splash sta sopra la tastiera, nella stessa finestra (non attivante), e si toglie da sola.
        root.Children.Add(keyboard);
        root.Children.Add(splash);
        return root;
    }

    /// <summary>Pulsante Chiudi: prima la conferma con due tasti grandi, sopra la tastiera.</summary>
    private void AskToClose()
    {
        if (root.Children.OfType<CloseConfirmView>().Any()) return;
        CloseConfirmView? confirm = null;
        confirm = new CloseConfirmView(Close, () => root.Children.Remove(confirm!));
        root.Children.Add(confirm);
    }
}
