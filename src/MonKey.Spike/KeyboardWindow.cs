using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.Input;
using MonKey.Spike.Native;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike;

/// <summary>
/// Finestra della tastiera: a tutto schermo sul monitor touch, sempre in primo piano
/// e soprattutto MAI attiva, così i tasti arrivano all'applicazione sull'altro schermo.
/// </summary>
internal sealed class KeyboardWindow : Window
{
    private readonly WindowsInputInjector injector = new();
    private readonly TextBlock status = new() { FontSize = 18, Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Center };
    private readonly DispatcherTimer statusTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private IntPtr hwnd;
    private SubclassProc? subclassProc;   // tenuto in un campo: il GC non deve raccoglierlo
    private readonly CursorOverlay overlay = new();
    private readonly VirtualCursor cursor;
    private PixelRect appScreen;          // lo schermo delle applicazioni (non quello della tastiera)

    private const int ArrowStep = 40;     // pixel fisici per pressione di ← / →

    public KeyboardWindow(int? screenIndex)
    {
        Title = "MonKey";
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));

        cursor = new VirtualCursor(() => hwnd, overlay.MoveTo);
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
        };
        Closed += (_, _) => overlay.Close();
        statusTimer.Tick += (_, _) =>
            status.Text = $"{ForegroundInfo.Describe(hwnd)}   |   Mouse dal tocco: {promotedMouseMessages}"
                        + $"   |   Virtuale: {cursor.Position.X},{cursor.Position.Y}";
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
        // Riga di stato in alto, poi tasti (2/3) e touchpad (1/3).
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Margin = new Thickness(16) };

        var exit = new Button { Content = "Chiudi", FontSize = 16, Focusable = false, Margin = new Thickness(16, 0, 0, 0) };
        exit.Click += (_, _) => Close();
        var statusBar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(exit, Dock.Right);
        statusBar.Children.Add(exit);
        statusBar.Children.Add(status);
        root.Children.Add(statusBar);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("2*,1*") };
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var keys = new Grid { RowDefinitions = new RowDefinitions("*,*,*,*") };
        body.Children.Add(keys);
        AddRow(keys, 0,
            ("A", () => injector.SendText("a")),
            ("B", () => injector.SendText("b")),
            ("C", () => injector.SendText("c")),
            ("È", () => injector.SendText("è")),
            ("@", () => injector.SendText("@")));
        AddRow(keys, 1,
            ("Spazio", () => injector.SendChord(Vk.Space)),
            ("⌫", () => injector.SendChord(Vk.Back)),
            ("Invio", () => injector.SendChord(Vk.Enter)));
        AddRow(keys, 2,
            // Per ora ← e → muovono il cursore virtuale, non inviano le frecce all'applicazione.
            ("←", () => cursor.MoveBy(-ArrowStep, 0)),
            ("→", () => cursor.MoveBy(ArrowStep, 0)),
            ("Ctrl+Z", () => injector.SendChord(Vk.Control, Vk.Z)),
            ("Ctrl+C", () => injector.SendChord(Vk.Control, Vk.C)),
            ("Ctrl+V", () => injector.SendChord(Vk.Control, Vk.V)));
        AddRow(keys, 3,
            ("Alt+Tab", () => injector.SendChord(Vk.Alt, Vk.Tab)),
            ("Win", () => injector.SendChord(Vk.LWin)),
            ("Esc", () => injector.SendChord(Vk.Escape)));

        var touchpad = new TouchpadArea(injector, cursor) { Margin = new Thickness(16, 8, 0, 8) };
        Grid.SetColumn(touchpad, 1);
        body.Children.Add(touchpad);

        return root;
    }

    private void AddRow(Grid keys, int row, params (string Label, Action Press)[] items)
    {
        var line = new UniformGrid { Rows = 1 };
        Grid.SetRow(line, row);
        foreach (var (label, press) in items)
        {
            var button = new Button
            {
                Content = label,
                FontSize = 44,
                Focusable = false,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8),
            };
            button.Click += (_, _) => press();
            line.Children.Add(button);
        }
        keys.Children.Add(line);
    }
}
