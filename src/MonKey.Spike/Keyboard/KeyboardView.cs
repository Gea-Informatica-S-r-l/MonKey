using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonKey.Spike.Keyboard;

/// <summary>
/// Disegna la pagina corrente su una griglia 8 x 4 e la ridisegna a ogni cambio di stato.
/// Sopra i tasti c'è una barra bassa: suggerimenti sulle colonne 1-6, diagnostica e Chiudi sulle 7-8.
/// Nella pagina touchpad mette il touchpad sulle colonne 1-7.
/// </summary>
/// <remarks>
/// <para>
/// I tasti non sono pulsanti: il dito lo segue la griglia intera, così chi appoggia la mano
/// nel punto sbagliato può correggere scivolando. Alla pressione si evidenzia il tasto sotto il dito,
/// l'evidenziazione segue il dito, e <b>al rilascio</b> parte il tasto evidenziato.
/// </para>
/// <para>
/// Nello spazio fra due tasti resta evidenziato l'ultimo (niente lampeggi); se il dito esce
/// dalla tastiera l'evidenziazione si spegne e al rilascio non parte niente: è il modo per annullare.
/// I tasti con pressione prolungata si riempiono dal basso mentre il dito ci resta sopra.
/// </para>
/// </remarks>
internal sealed class KeyboardView : Grid
{
    private const double KeyGap = 6;                                       // metà dello spazio fra due tasti
    private static readonly TimeSpan LongPressTime = TimeSpan.FromMilliseconds(500);

    private static readonly IBrush NormalBrush = Rgb(0x34, 0x3A, 0x46);
    private static readonly IBrush KeypadBrush = Rgb(0x26, 0x30, 0x44);
    private static readonly IBrush ToggleBrush = Rgb(0x1F, 0x4E, 0x8C);
    private static readonly IBrush OnceBrush = Rgb(0x2F, 0x6F, 0xD6);
    private static readonly IBrush LockedBrush = Rgb(0xD9, 0x82, 0x2B);
    private static readonly IBrush HighlightBrush = Rgb(0x5E, 0x6E, 0x8A);
    private static readonly IBrush HighlightBorderBrush = Rgb(0x8C, 0xC4, 0xFF);
    private static readonly IBrush HoldFillBrush = new SolidColorBrush(Color.FromArgb(0x90, 0x6F, 0xB4, 0xFF));
    private static readonly IBrush LightText = Rgb(0xEE, 0xEE, 0xEE);
    private static readonly IBrush SuggestionBrush = Rgb(0x26, 0x2C, 0x38);
    private static readonly IBrush DimText = Rgb(0x8A, 0x92, 0xA0);

    // Disegni sui tasti (mouse del touchpad): pulsante premuto arancione come il cursore virtuale,
    // margine fra il disegno e il bordo del tasto.
    private static readonly IBrush MouseButtonBrush = Rgb(0xFF, 0x8C, 0x00);
    private const double IconMargin = 22;

    // Emoticon a colori: il carattere di Windows con i glifi colorati (su macOS sarà "Apple Color Emoji").
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private const double EmojiLineHeight = 1.4;   // altezza della riga rispetto alla dimensione del carattere

    // Altezza della barra dei suggerimenti rispetto a una fila di tasti (circa il doppio della vecchia riga di stato).
    // Più avanti diventerà un'opzione regolabile.
    private const double SuggestionBarHeight = 0.36;

    private readonly KeyboardController controller;
    private readonly Control touchpad;
    private readonly Control statusArea;
    private readonly List<KeyVisual> keys = new();
    private readonly DispatcherTimer holdTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch held = new();
    private KeyVisual? current;        // tasto evidenziato
    private IPointer? activePointer;   // si segue un dito alla volta
    private bool longPressFired;       // dopo la pressione prolungata il dito è ignorato fino al rilascio
    private bool renderQueued;

    private sealed record KeyVisual(KeyDef Def, Border Body, Border Fill, IBrush BaseBrush);

    /// <param name="statusArea">Diagnostica e Chiudi: nella barra in alto, colonne 7-8.</param>
    public KeyboardView(KeyboardController controller, Control touchpad, Control statusArea)
    {
        this.controller = controller;
        this.touchpad = touchpad;
        this.statusArea = statusArea;
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*");
        RowDefinitions.Add(new RowDefinition(SuggestionBarHeight, GridUnitType.Star));
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        Background = Brushes.Transparent;   // anche gli spazi fra i tasti ricevono il dito

        // Il touchpad gestisce da sé i suoi eventi (Handled): qui arrivano solo quelli dei tasti.
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble);
        AddHandler(PointerCaptureLostEvent, (_, e) => { if (e.Pointer == activePointer) EndGesture(); },
            RoutingStrategies.Bubble);
        holdTimer.Tick += (_, _) => OnHoldTick();

        controller.State.Changed += QueueRender;
        controller.Typing.Changed += QueueRender;   // i suggerimenti cambiano a ogni lettera
        Render();
    }

    private void QueueRender()
    {
        if (renderQueued) return;
        renderQueued = true;
        Dispatcher.UIThread.Post(Render);
    }

    // --- Disegno ------------------------------------------------------------

    private void Render()
    {
        renderQueued = false;
        SetCurrent(null);
        keys.Clear();
        Children.Clear();

        SetRow(statusArea, 0);
        SetColumn(statusArea, 6);
        SetColumnSpan(statusArea, 2);
        Children.Add(statusArea);

        if (controller.State.Page == KeyboardPage.Touchpad)
        {
            touchpad.Margin = new Thickness(KeyGap);
            SetRow(touchpad, 1);
            SetRowSpan(touchpad, 4);
            SetColumn(touchpad, 0);
            SetColumnSpan(touchpad, 7);
            Children.Add(touchpad);
        }

        foreach (var def in KeyboardLayouts.Suggestions(controller).Concat(KeyboardLayouts.For(controller)))
        {
            var key = CreateKey(def);
            keys.Add(key);
            Children.Add(key.Body);
        }
    }

    private static KeyVisual CreateKey(KeyDef def)
    {
        var (background, foreground) = def.Style switch
        {
            KeyStyle.Keypad => (KeypadBrush, LightText),
            KeyStyle.Toggle => (ToggleBrush, Brushes.White),
            KeyStyle.ModifierOnce => (OnceBrush, Brushes.White),
            KeyStyle.ModifierLocked => (LockedBrush, Brushes.Black),
            KeyStyle.Suggestion => (SuggestionBrush, LightText),
            _ => (NormalBrush, LightText),
        };

        var fill = new Border
        {
            Background = HoldFillBrush,
            CornerRadius = new CornerRadius(12),
            VerticalAlignment = VerticalAlignment.Bottom,
            Height = 0,
        };
        var label = new TextBlock
        {
            FontSize = def.FontSize,
            FontWeight = FontWeight.Medium,
            Foreground = foreground,
            TextWrapping = def.Style == KeyStyle.Suggestion ? TextWrapping.NoWrap : TextWrapping.Wrap,
            FontFamily = def.Style == KeyStyle.Emoji ? EmojiFont : FontFamily.Default,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (def.Style == KeyStyle.Emoji)
        {
            // I glifi a colori escono dalla riga calcolata sulle metriche del carattere: con il taglio
            // dei testi lunghi la parte alta viene tagliata. Un'emoticon non va mai accorciata né spezzata,
            // e la riga più alta le lascia spazio sopra.
            label.TextTrimming = TextTrimming.None;
            label.TextWrapping = TextWrapping.NoWrap;
            label.ClipToBounds = false;
            label.LineHeight = def.FontSize * EmojiLineHeight;
        }
        if (def.DimLength > 0)
        {
            // La parte già scritta in grigio, quella che verrà aggiunta in chiaro.
            label.Inlines = new InlineCollection
            {
                new Run(def.Label[..def.DimLength]) { Foreground = DimText },
                new Run(def.Label[def.DimLength..]),
            };
        }
        else label.Text = def.Label;
        var content = new Panel { IsHitTestVisible = false };
        content.Children.Add(fill);
        content.Children.Add(def.Icon == KeyIcon.None ? label : CreateIcon(def.Icon, foreground));

        var body = new Border
        {
            Child = content,
            Background = background,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(3),   // sempre 3: l'evidenziazione cambia solo il colore
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
        };
        SetRow(body, def.Row + 1);   // la riga 0 della griglia è la barra dei suggerimenti
        SetColumn(body, def.Column);
        SetColumnSpan(body, def.Span);
        return new KeyVisual(def, body, fill, background);
    }

    /// <summary>
    /// Mouse disegnato in un riquadro 60 x 90, ridimensionato sul tasto: contorno, divisione
    /// dei due pulsanti e, in arancione come il cursore virtuale, il pulsante che il tasto preme.
    /// </summary>
    private static Control CreateIcon(KeyIcon icon, IBrush foreground)
    {
        var button = icon == KeyIcon.MouseRight
            ? "M32,7 A23,23 0 0 1 53,30 V35 H32 Z"
            : "M28,7 A23,23 0 0 0 7,30 V35 H28 Z";
        var drawing = new Panel { Width = 60, Height = 90 };
        drawing.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(button),
            Fill = MouseButtonBrush,
        });
        drawing.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            // Corpo arrotondato, poi la linea fra i pulsanti e quella sotto di essi.
            Data = Geometry.Parse("M4,30 A26,26 0 0 1 56,30 V60 A26,26 0 0 1 4,60 Z M30,4 V37 M4,37 H56"),
            Stroke = foreground,
            StrokeThickness = 4,
            StrokeJoin = PenLineJoin.Round,
        });
        return new Viewbox
        {
            Child = drawing,
            Stretch = Stretch.Uniform,
            Margin = new Thickness(IconMargin),
        };
    }

    // --- Dito: pressione, scivolamento, rilascio -----------------------------

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (activePointer != null) return;   // un secondo dito non conta
        activePointer = e.Pointer;
        longPressFired = false;
        e.Pointer.Capture(this);
        SetCurrent(KeyAt(e.GetPosition(this)));
        e.Handled = true;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer || longPressFired) return;
        var p = e.GetPosition(this);
        if (!new Rect(Bounds.Size).Contains(p)) SetCurrent(null);   // fuori dalla tastiera: annulla
        else if (KeyAt(p) is { } key) SetCurrent(key);              // sugli spazi resta l'ultimo
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer) return;
        var key = longPressFired ? null : current;
        EndGesture();
        e.Pointer.Capture(null);
        key?.Def.Press();
        e.Handled = true;
    }

    private void EndGesture()
    {
        activePointer = null;
        longPressFired = false;
        SetCurrent(null);
    }

    private KeyVisual? KeyAt(Point p) => keys.FirstOrDefault(k => k.Body.Bounds.Contains(p));

    /// <summary>Sposta l'evidenziazione; sui tasti con pressione prolungata fa partire il conteggio.</summary>
    private void SetCurrent(KeyVisual? key)
    {
        if (key == current) return;
        if (current != null)
        {
            current.Body.Background = current.BaseBrush;
            current.Body.BorderBrush = Brushes.Transparent;
            current.Fill.Height = 0;
        }
        holdTimer.Stop();
        held.Reset();

        current = key;
        if (current == null) return;
        current.Body.Background = current.Def.Style is KeyStyle.Normal or KeyStyle.Suggestion or KeyStyle.Emoji
            ? HighlightBrush : current.BaseBrush;
        current.Body.BorderBrush = HighlightBorderBrush;
        if (current.Def.LongPress != null)
        {
            held.Start();
            holdTimer.Start();
        }
    }

    private void OnHoldTick()
    {
        if (current?.Def.LongPress is not { } longPress) { holdTimer.Stop(); return; }
        var progress = Math.Min(1.0, held.Elapsed / LongPressTime);
        current.Fill.Height = current.Body.Bounds.Height * progress;
        if (progress < 1.0) return;

        // Scattato: il rilascio che seguirà non deve valere anche come tocco,
        // nemmeno sul tasto che la nuova pagina mette sotto il dito.
        longPressFired = true;
        SetCurrent(null);
        longPress();
    }

    private static IBrush Rgb(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
}
