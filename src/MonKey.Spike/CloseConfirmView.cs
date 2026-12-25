using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonKey.Spike;

/// <summary>
/// Conferma della chiusura: pannello sopra la tastiera velata, nella stessa finestra (non ruba il fuoco),
/// con la domanda e due tasti grandi. A sinistra Chiudi (rosso), a destra Annulla: il pulsante Chiudi
/// sta in alto a destra, così un doppio tocco o un rimbalzo finisce su Annulla.
/// Come i tasti, partono al rilascio, e solo se il dito si stacca sullo stesso tasto.
/// </summary>
internal sealed class CloseConfirmView : Grid
{
    private const double QuestionSize = 44;
    private const double ButtonTextSize = 64;
    private const double Gap = 48;   // fra i due tasti e dai bordi

    private static readonly IBrush DimBrush = new SolidColorBrush(Color.FromArgb(0xD0, 0, 0, 0));
    private static readonly IBrush CloseBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30));
    private static readonly IBrush CancelBrush = new SolidColorBrush(Color.FromRgb(0x34, 0x3A, 0x46));
    private static readonly IBrush PressedBorder = new SolidColorBrush(Color.FromRgb(0x8C, 0xC4, 0xFF));

    public CloseConfirmView(Action close, Action cancel)
    {
        Background = DimBrush;   // copre la tastiera: i tocchi fuori dai tasti non arrivano sotto
        RowDefinitions = new RowDefinitions("Auto,*");
        ColumnDefinitions = new ColumnDefinitions("*,*");
        Margin = new Thickness(0);

        var question = new TextBlock
        {
            Text = "Chiudere MonKey?",
            FontSize = QuestionSize,
            FontWeight = FontWeight.Medium,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(Gap, Gap, Gap, 0),
        };
        SetColumnSpan(question, 2);
        Children.Add(question);

        Children.Add(BigButton("Chiudi", CloseBrush, close, 0, new Thickness(Gap, Gap, Gap / 2, Gap)));
        Children.Add(BigButton("Annulla", CancelBrush, cancel, 1, new Thickness(Gap / 2, Gap, Gap, Gap)));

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
            CornerRadius = new CornerRadius(24),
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
