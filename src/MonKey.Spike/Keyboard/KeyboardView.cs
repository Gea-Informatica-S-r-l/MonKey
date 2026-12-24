using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonKey.Spike.Keyboard;

/// <summary>
/// Disegna la pagina corrente su una griglia 8 x 4 e la ridisegna a ogni cambio di stato.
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

    private readonly KeyboardController controller;
    private readonly Control touchpad;
    private readonly List<KeyVisual> keys = new();
    private readonly DispatcherTimer holdTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch held = new();
    private KeyVisual? current;        // tasto evidenziato
    private IPointer? activePointer;   // si segue un dito alla volta
    private bool longPressFired;       // dopo la pressione prolungata il dito è ignorato fino al rilascio
    private bool renderQueued;

    private sealed record KeyVisual(KeyDef Def, Border Body, Border Fill, IBrush BaseBrush);

    public KeyboardView(KeyboardController controller, Control touchpad)
    {
        this.controller = controller;
        this.touchpad = touchpad;
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*");
        RowDefinitions = new RowDefinitions("*,*,*,*");
        Background = Brushes.Transparent;   // anche gli spazi fra i tasti ricevono il dito

        // Il touchpad gestisce da sé i suoi eventi (Handled): qui arrivano solo quelli dei tasti.
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble);
        AddHandler(PointerCaptureLostEvent, (_, e) => { if (e.Pointer == activePointer) EndGesture(); },
            RoutingStrategies.Bubble);
        holdTimer.Tick += (_, _) => OnHoldTick();

        controller.State.Changed += () =>
        {
            if (renderQueued) return;
            renderQueued = true;
            Dispatcher.UIThread.Post(Render);
        };
        Render();
    }

    // --- Disegno ------------------------------------------------------------

    private void Render()
    {
        renderQueued = false;
        SetCurrent(null);
        keys.Clear();
        Children.Clear();

        if (controller.State.Page == KeyboardPage.Touchpad)
        {
            touchpad.Margin = new Thickness(KeyGap);
            SetRow(touchpad, 0);
            SetRowSpan(touchpad, 4);
            SetColumn(touchpad, 0);
            SetColumnSpan(touchpad, 7);
            Children.Add(touchpad);
        }

        foreach (var def in KeyboardLayouts.For(controller))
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
            Text = def.Label,
            FontSize = def.FontSize,
            FontWeight = FontWeight.Medium,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var content = new Panel { IsHitTestVisible = false };
        content.Children.Add(fill);
        content.Children.Add(label);

        var body = new Border
        {
            Child = content,
            Background = background,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(3),   // sempre 3: l'evidenziazione cambia solo il colore
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
        };
        SetRow(body, def.Row);
        SetColumn(body, def.Column);
        SetColumnSpan(body, def.Span);
        return new KeyVisual(def, body, fill, background);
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
        current.Body.Background = current.Def.Style == KeyStyle.Normal ? HighlightBrush : current.BaseBrush;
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
