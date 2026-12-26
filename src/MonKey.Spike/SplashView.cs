using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace MonKey.Spike;

/// <summary>
/// Splash all'avvio: un riquadro chiaro con gli angoli arrotondati, grande un terzo dello schermo
/// e centrato sopra la tastiera (velata). Dentro: la scritta MonKey in alto a sinistra,
/// la scimmietta al centro, il logo Gea piccolo in basso a destra, il tasto info in basso a sinistra.
/// Dopo <see cref="ShowTime"/> sfuma e si toglie da sola; un tocco la salta subito, tranne sul tasto info,
/// che apre la pagina About (e intanto la splash non scade: si toglie quando l'About si chiude).
/// </summary>
/// <remarks>
/// È un pannello sopra la tastiera, dentro la stessa finestra, non una finestra separata:
/// così eredita il "mai attiva" e non ruba il fuoco all'applicazione sull'altro schermo.
/// Lo sfondo è chiaro perché "Mon" nella scritta è nero.
/// </remarks>
internal sealed class SplashView : Grid
{
    private static readonly TimeSpan ShowTime = TimeSpan.FromMilliseconds(4000);
    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(400);
    private static readonly IBrush CardBackground = new SolidColorBrush(Color.FromRgb(0xFA, 0xF7, 0xF2));
    private static readonly IBrush Dim = new SolidColorBrush(Color.FromArgb(0x80, 0x00, 0x00, 0x00));   // vela la tastiera dietro

    // Il riquadro è grande un terzo dello schermo in ciascuna direzione, centrato (resta 16:9).
    private const double CardFraction = 1.0 / 3;
    private const double CardRadius = 24;

    // Proporzioni dentro il riquadro, in % (parti di una griglia a stelle).
    private const double MonkeyHeight = 62;   // % dell'altezza
    private const double NameWidth = 34;      // % della larghezza
    private const double GeaWidth = 18;       // % della larghezza
    private const double EdgeMargin = 4;      // % dal bordo, per scritta e logo Gea

    private const double InfoIconSize = 30;

    private bool closing;
    private bool aboutOpen;   // con l'About aperto il conto alla rovescia non chiude

    /// <summary>Tasto info: chi ascolta apre l'About e, quando si chiude, chiama l'azione ricevuta.</summary>
    public event Action<Action>? AboutRequested;

    public SplashView()
    {
        Background = Dim;
        double side = (1 - CardFraction) / 2;
        foreach (var f in new[] { side, CardFraction, side })
        {
            ColumnDefinitions.Add(new ColumnDefinition(f, GridUnitType.Star));
            RowDefinitions.Add(new RowDefinition(f, GridUnitType.Star));
        }

        // Il margine verticale vale quanto quello orizzontale nel riquadro 16:9.
        const double edgeV = EdgeMargin * 16 / 9;

        // Scimmietta al centro.
        var monkey = Layer(
            columns: [100], rows: [(100 - MonkeyHeight) / 2, MonkeyHeight, (100 - MonkeyHeight) / 2],
            Picture("Logo.png", HorizontalAlignment.Center, VerticalAlignment.Center), column: 0, row: 1);

        // Scritta in alto a sinistra (la riga è più alta del necessario: comanda la larghezza).
        var name = Layer(
            columns: [EdgeMargin, NameWidth, 100 - EdgeMargin - NameWidth], rows: [edgeV, 20, 80 - edgeV],
            Picture("MonKeyName.png", HorizontalAlignment.Left, VerticalAlignment.Top), column: 1, row: 1);

        // Logo Gea in basso a destra.
        var gea = Layer(
            columns: [100 - GeaWidth - EdgeMargin, GeaWidth, EdgeMargin], rows: [90 - edgeV, 10, edgeV],
            Picture("Gea.png", HorizontalAlignment.Right, VerticalAlignment.Bottom), column: 1, row: 1);

        var info = InfoKey();

        var content = new Panel();
        content.Children.Add(monkey);
        content.Children.Add(name);
        content.Children.Add(gea);
        content.Children.Add(info);

        var card = new Border
        {
            Child = content,
            Background = CardBackground,
            CornerRadius = new CornerRadius(CardRadius),
            ClipToBounds = true,
            BoxShadow = BoxShadows.Parse("0 8 32 0 #80000000"),
        };
        SetColumn(card, 1);
        SetRow(card, 1);
        Children.Add(card);

        Transitions = new Transitions { new DoubleTransition { Property = OpacityProperty, Duration = FadeTime } };
        PointerPressed += (_, e) => { Close(); e.Handled = true; };
    }

    /// <summary>Fa partire il conto alla rovescia (all'apertura della finestra).</summary>
    public void Start() => DispatcherTimer.RunOnce(() => { if (!aboutOpen) Close(); }, ShowTime);

    /// <summary>Tasto info, in basso a sinistra: al rilascio sopra di esso apre l'About.</summary>
    private Border InfoKey()
    {
        var key = new Border
        {
            Width = 64,
            Height = 64,
            Margin = new Thickness(14),
            CornerRadius = new CornerRadius(32),
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = new TextBlock
            {
                Text = Icons.Info,
                FontFamily = Icons.Font,
                FontSize = InfoIconSize,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            },
        };
        IPointer? pressed = null;
        key.PointerPressed += (_, e) =>
        {
            pressed = e.Pointer;
            e.Pointer.Capture(key);
            e.Handled = true;   // non salta la splash
        };
        key.PointerReleased += (_, e) =>
        {
            if (e.Pointer != pressed) return;
            pressed = null;
            e.Pointer.Capture(null);
            e.Handled = true;
            if (!new Rect(key.Bounds.Size).Contains(e.GetPosition(key)) || closing) return;
            aboutOpen = true;
            AboutRequested?.Invoke(Close);
        };
        return key;
    }

    /// <summary>Sfuma e si toglie; da subito i tocchi passano alla tastiera.</summary>
    private void Close()
    {
        if (closing) return;
        closing = true;
        IsHitTestVisible = false;
        Opacity = 0;
        DispatcherTimer.RunOnce(() => (Parent as Panel)?.Children.Remove(this), FadeTime);
    }

    /// <summary>Una griglia a tutto schermo (colonne e righe in percentuale) con un solo elemento nella cella indicata.</summary>
    private static Grid Layer(double[] columns, double[] rows, Control child, int column, int row)
    {
        var grid = new Grid { IsHitTestVisible = false };
        foreach (var c in columns) grid.ColumnDefinitions.Add(new ColumnDefinition(c, GridUnitType.Star));
        foreach (var r in rows) grid.RowDefinitions.Add(new RowDefinition(r, GridUnitType.Star));
        SetColumn(child, column);
        SetRow(child, row);
        grid.Children.Add(child);
        return grid;
    }

    private static Image Picture(string file, HorizontalAlignment horizontal, VerticalAlignment vertical) => new()
    {
        Source = new Bitmap(AssetLoader.Open(new Uri($"avares://MonKey.Spike/Assets/{file}"))),
        Stretch = Stretch.Uniform,
        HorizontalAlignment = horizontal,
        VerticalAlignment = vertical,
    };
}
