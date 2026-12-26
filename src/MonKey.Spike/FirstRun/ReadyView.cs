using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonKey.Spike.FirstRun;

/// <summary>
/// Ultimo passo del primo avvio, sopra la tastiera nella stessa finestra: "MonKey è pronto", con ⚙ per
/// ricordare dove si cambiano le scelte, e ✓ arancione dove sulla tastiera c'è ⇄ (stessa griglia delle opzioni).
/// ✓ parte al rilascio sul tasto; uscendo col dito non parte niente.
/// </summary>
internal sealed class ReadyView : Grid
{
    // Spiegazioni, non comandi: con le altre lingue verranno dal file della lingua.
    private const string ReadyTitle = "MonKey è pronto";
    private const string ChangeHint = "  per cambiare queste scelte";

    private const double KeyGap = 6;
    private const double TitleSize = 72;
    private const double HintSize = 40;
    private const double CheckSize = 56;

    private static readonly IBrush PanelBrush = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));
    private static readonly IBrush DoneBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x82, 0x2B));
    private static readonly IBrush HighlightBorder = new SolidColorBrush(Color.FromRgb(0x8C, 0xC4, 0xFF));
    private static readonly IBrush LightText = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE));
    private static readonly IBrush DimText = new SolidColorBrush(Color.FromRgb(0x8A, 0x92, 0xA0));

    private readonly Border done;
    private readonly Action close;
    private IPointer? activePointer;

    public ReadyView(Settings settings, Action close)
    {
        this.close = close;
        Background = PanelBrush;   // copre la tastiera
        Margin = new Thickness(6);
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*");
        RowDefinitions.Add(new RowDefinition(settings.SuggestionBarHeight, GridUnitType.Star));
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));

        var title = new TextBlock
        {
            Text = ReadyTitle,
            FontSize = TitleSize,
            FontWeight = FontWeight.Medium,
            Foreground = LightText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        Place(title, 1, 0, 8, 2);

        var hint = new TextBlock
        {
            FontSize = HintSize,
            Foreground = DimText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        hint.Inlines!.Add(new Run(Icons.Settings) { FontFamily = Icons.Font });
        hint.Inlines.Add(new Run(ChangeHint));
        Place(hint, 3, 0, 8, 1);

        done = new Border
        {
            Child = new TextBlock
            {
                Text = Icons.Check,
                FontFamily = Icons.Font,
                FontSize = CheckSize,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            Background = DoneBrush,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
        };
        Place(done, 4, 7, 1, 1);

        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble);
    }

    private void Place(Control control, int row, int column, int columnSpan, int rowSpan)
    {
        SetRow(control, row);
        SetColumn(control, column);
        SetColumnSpan(control, columnSpan);
        SetRowSpan(control, rowSpan);
        Children.Add(control);
    }

    private bool OnDone(PointerEventArgs e) => new Rect(done.Bounds.Size).Contains(e.GetPosition(done));

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (activePointer != null) return;
        activePointer = e.Pointer;
        e.Pointer.Capture(this);
        done.BorderBrush = OnDone(e) ? HighlightBorder : Brushes.Transparent;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer) return;
        e.Handled = true;
        done.BorderBrush = OnDone(e) ? HighlightBorder : Brushes.Transparent;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer) return;
        e.Handled = true;
        activePointer = null;
        e.Pointer.Capture(null);
        done.BorderBrush = Brushes.Transparent;
        if (OnDone(e)) close();
    }
}
