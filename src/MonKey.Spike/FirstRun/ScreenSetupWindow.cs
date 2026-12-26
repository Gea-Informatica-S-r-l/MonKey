using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonKey.Spike.FirstRun;

/// <summary>
/// Una pagina del primo avvio a tutto schermo, una per schermo (le guida <see cref="ScreenSetup"/>):
/// scelta dello schermo della tastiera, poi prova del tocco.
/// </summary>
/// <remarks>
/// Nella prova del tocco tutte le finestre mostrano la stessa pagina: se il tocco non è ancora abbinato allo
/// schermo giusto, Windows lo porta su un altro schermo nella stessa posizione relativa, così i tasti
/// (abbina, salta) funzionano anche lì. I tasti partono al rilascio sullo stesso tasto, col dito o col mouse.
/// </remarks>
internal sealed class ScreenSetupWindow : Window
{
    // Testi delle pagine: sono spiegazioni, non comandi; con le altre lingue verranno dal file della lingua.
    private const string ChoiceTitle = "Dove vuoi la tastiera?";
    private const string TouchTitle = "Tocca il cerchio sullo schermo della tastiera";
    private const string WrongTitle = "Il tocco arriva sullo schermo {0} invece che sullo schermo {1}";
    private const string SuccessTitle = "Il tocco funziona";
    private const string PairLabel = "Abbina il tocco";
    private const string SkipLabel = "Salta";

    private const double TitleSize = 44;
    private const double NumberSize = 220;
    private const double KeyLabelSize = 40;
    private const double CheckSize = 180;
    private const double CircleSize = 260;
    private const double Gap = 12;

    private static readonly IBrush Background1 = Rgb(0x18, 0x1B, 0x22);   // come la tastiera
    private static readonly IBrush KeyBrush = Rgb(0x34, 0x3A, 0x46);
    private static readonly IBrush PlainBrush = Rgb(0x26, 0x2C, 0x38);
    private static readonly IBrush OrangeBrush = Rgb(0xD9, 0x82, 0x2B);
    private static readonly IBrush GreenBrush = Rgb(0x3C, 0xA0, 0x5A);
    private static readonly IBrush HighlightBorder = Rgb(0x8C, 0xC4, 0xFF);
    private static readonly IBrush LightText = Rgb(0xEE, 0xEE, 0xEE);
    private static readonly IBrush DimText = Rgb(0x8A, 0x92, 0xA0);

    private readonly List<(Border Body, Action Action)> keys = new();
    private (Border Body, Action Action)? pressedKey;
    private IPointer? activePointer;

    public ScreenSetupWindow(int number)
    {
        Number = number;
        Title = "MonKey";
        Background = Background1;
        WindowDecorations = WindowDecorations.None;
        // Il tocco è sempre gestito: Avalonia non lo passa a Windows, che lo trasformerebbe anche in mouse
        // (un tasto partirebbe due volte).
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, (_, e) => { if (e.Pointer.Type != PointerType.Mouse) e.Handled = true; },
            RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble, handledEventsToo: true);
        Opened += (_, _) => WindowState = WindowState.FullScreen;
    }

    /// <summary>Numero dello schermo mostrato all'utente (da sinistra, a partire da 1).</summary>
    public int Number { get; }

    /// <summary>Un tocco (non il mouse) su questa finestra, mentre si prova il tocco.</summary>
    public event Action<ScreenSetupWindow>? TouchSeen;

    public bool TouchTestActive { get; set; }

    public void PlaceOn(PixelRect bounds)
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = bounds.Position + new PixelPoint(40, 40);
        Width = 800;
        Height = 600;
    }

    /// <summary>Passo 1: il numero di questo schermo e ✓ per mettere qui la tastiera.</summary>
    public void ShowChoice(Action chosen)
    {
        var grid = Page(ChoiceTitle);
        Place(grid, Body(Label(Number.ToString(), NumberSize, DimText), PlainBrush), 1, 0);
        AddKey(grid, Label(Icons.Check, CheckSize, Brushes.Black, icon: true), OrangeBrush, chosen, 1, 1);
        Content = grid;
    }

    public enum TouchState { Waiting, Wrong, Success }

    /// <summary>Passo 2: il cerchio da toccare, abbina e salta. <paramref name="wrongScreen"/>: dove è arrivato il tocco.</summary>
    public void ShowTouchTest(TouchState state, int keyboardScreen, int wrongScreen, Action pair, Action skip)
    {
        var title = state switch
        {
            TouchState.Wrong => string.Format(WrongTitle, wrongScreen, keyboardScreen),
            TouchState.Success => SuccessTitle,
            _ => TouchTitle,
        };
        var grid = Page(title);
        var circleColor = state == TouchState.Success ? GreenBrush : OrangeBrush;
        var circle = new Grid { Width = CircleSize, Height = CircleSize, IsHitTestVisible = false };
        circle.Children.Add(new Ellipse { Stroke = circleColor, StrokeThickness = 10 });
        if (state == TouchState.Success)
            circle.Children.Add(Label(Icons.Check, CheckSize, GreenBrush, icon: true));
        Grid.SetRow(circle, 1);
        Grid.SetColumnSpan(circle, 2);
        grid.Children.Add(circle);

        grid.RowDefinitions[1].Height = new GridLength(3, GridUnitType.Star);
        grid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        if (state != TouchState.Success)
        {
            AddKey(grid, Label(PairLabel, KeyLabelSize, LightText), KeyBrush, pair, 2, 0);
            AddKey(grid, Label(SkipLabel, KeyLabelSize, LightText), KeyBrush, skip, 2, 1);
        }
        Content = grid;
    }

    // --- Disegno ------------------------------------------------------------

    /// <summary>Pagina: numero dello schermo in alto a sinistra, titolo, e una riga per il contenuto (2 colonne).</summary>
    private Grid Page(string title)
    {
        keys.Clear();
        pressedKey = null;
        var grid = new Grid
        {
            Margin = new Thickness(Gap),
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,*"),
        };
        var heading = Label(title, TitleSize, LightText);
        heading.Margin = new Thickness(0, Gap * 3);
        heading.TextWrapping = TextWrapping.Wrap;
        heading.TextAlignment = TextAlignment.Center;
        Grid.SetColumnSpan(heading, 2);
        grid.Children.Add(heading);

        var number = Label(Number.ToString(), TitleSize, DimText);
        number.HorizontalAlignment = HorizontalAlignment.Left;
        number.VerticalAlignment = VerticalAlignment.Top;
        number.Margin = new Thickness(Gap * 2);
        Grid.SetColumnSpan(number, 2);
        grid.Children.Add(number);
        return grid;
    }

    private void AddKey(Grid grid, Control content, IBrush brush, Action action, int row, int column)
    {
        var body = Body(content, brush);
        Place(grid, body, row, column);
        keys.Add((body, action));
    }

    private static void Place(Grid grid, Control control, int row, int column)
    {
        Grid.SetRow(control, row);
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static Border Body(Control content, IBrush brush) => new()
    {
        Child = content,
        Background = brush,
        BorderBrush = Brushes.Transparent,
        BorderThickness = new Thickness(4),
        CornerRadius = new CornerRadius(18),
        Margin = new Thickness(Gap),
    };

    private static TextBlock Label(string text, double size, IBrush foreground, bool icon = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = FontWeight.Medium,
            Foreground = foreground,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        if (icon) label.FontFamily = Icons.Font;
        return label;
    }

    // --- Dito e mouse ---------------------------------------------------------

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse) e.Handled = true;
        if (activePointer != null) return;
        if (TouchTestActive && e.Pointer.Type == PointerType.Touch) TouchSeen?.Invoke(this);
        activePointer = e.Pointer;
        pressedKey = KeyAt(e, true);
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse) e.Handled = true;
        if (e.Pointer != activePointer) return;
        activePointer = null;
        var pressed = pressedKey;
        pressedKey = null;
        if (pressed is { } key)
        {
            key.Body.BorderBrush = Brushes.Transparent;
            if (KeyAt(e, false)?.Body == key.Body) key.Action();
        }
    }

    private (Border Body, Action Action)? KeyAt(PointerEventArgs e, bool highlight)
    {
        foreach (var key in keys)
        {
            if (!new Rect(key.Body.Bounds.Size).Contains(e.GetPosition(key.Body))) continue;
            if (highlight) key.Body.BorderBrush = HighlightBorder;
            return key;
        }
        return null;
    }

    private static IBrush Rgb(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
}
