using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonKey.Spike;

/// <summary>
/// Conferma della chiusura: riquadro sopra la tastiera velata, nella stessa finestra (non ruba il fuoco),
/// largo e alto metà della tastiera, con la domanda e due tasti grandi. Il riquadro sta in alto a destra,
/// sotto ✕: a sinistra Chiudi (rosso), a destra Annulla, così un doppio tocco o un rimbalzo finisce su Annulla.
/// Come i tasti, partono al rilascio, e solo se il dito si stacca sullo stesso tasto.
/// </summary>
internal sealed class CloseConfirmView : Grid
{
    private const double QuestionSize = 36;
    private const double ButtonTextSize = 48;
    private const double Gap = 24;   // fra i due tasti e dai bordi del riquadro

    private static readonly IBrush DimBrush = new SolidColorBrush(Color.FromArgb(0xD0, 0, 0, 0));
    private static readonly IBrush CloseBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30));
    private static readonly IBrush PanelBrush = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));
    private static readonly IBrush CancelBrush = new SolidColorBrush(Color.FromRgb(0x34, 0x3A, 0x46));
    private static readonly IBrush PressedBorder = new SolidColorBrush(Color.FromRgb(0x8C, 0xC4, 0xFF));

    public CloseConfirmView(Action close, Action cancel)
    {
        Background = DimBrush;   // copre la tastiera: i tocchi fuori dai tasti non arrivano sotto
        // Quattro quarti: il riquadro sta in quello in alto a destra.
        RowDefinitions = new RowDefinitions("*,*");
        ColumnDefinitions = new ColumnDefinitions("*,*");

        var panel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            ColumnDefinitions = new ColumnDefinitions("*,*"),
        };
        var frame = new Border
        {
            Child = panel,
            Background = PanelBrush,
            CornerRadius = new CornerRadius(24),
            Margin = new Thickness(12),
        };
        SetColumn(frame, 1);
        Children.Add(frame);

        var question = new TextBlock
        {
            Text = Localization.Strings.Current.CloseQuestion,
            FontSize = QuestionSize,
            FontWeight = FontWeight.Medium,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(Gap, Gap, Gap, 0),
        };
        SetColumnSpan(question, 2);
        panel.Children.Add(question);

        panel.Children.Add(BigButton(Localization.Strings.Current.Close, CloseBrush, close, 0, new Thickness(Gap, Gap, Gap / 2, Gap)));
        panel.Children.Add(BigButton(Localization.Strings.Current.Cancel, CancelBrush, cancel, 1, new Thickness(Gap / 2, Gap, Gap, Gap)));

        // Nessun tocco deve passare alla tastiera sotto il pannello.
        PointerPressed += (_, e) => e.Handled = true;
        PointerReleased += (_, e) => e.Handled = true;
    }

    private static Border BigButton(string text, IBrush background, Action action, int column, Thickness margin)
    {
        var button = new Border
        {
            Background = background,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(4),
            CornerRadius = new CornerRadius(18),
            Margin = margin,
            Child = new TextBlock
            {
                Text = text,
                FontSize = ButtonTextSize,
                FontWeight = FontWeight.Medium,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            },
        };
        SetRow(button, 1);
        SetColumn(button, column);

        IPointer? pressed = null;
        bool Inside(PointerEventArgs e) => new Rect(button.Bounds.Size).Contains(e.GetPosition(button));
        button.PointerPressed += (_, e) =>
        {
            pressed = e.Pointer;
            e.Pointer.Capture(button);
            button.BorderBrush = PressedBorder;
            e.Handled = true;
        };
        button.PointerMoved += (_, e) =>
        {
            if (e.Pointer == pressed) button.BorderBrush = Inside(e) ? PressedBorder : Brushes.Transparent;
        };
        button.PointerReleased += (_, e) =>
        {
            if (e.Pointer != pressed) return;
            pressed = null;
            bool inside = Inside(e);
            e.Pointer.Capture(null);
            button.BorderBrush = Brushes.Transparent;
            e.Handled = true;
            if (inside) action();   // staccando fuori dal tasto non succede niente
        };
        button.PointerCaptureLost += (_, e) =>
        {
            if (e.Pointer != pressed) return;
            pressed = null;
            button.BorderBrush = Brushes.Transparent;
        };
        return button;
    }
}
