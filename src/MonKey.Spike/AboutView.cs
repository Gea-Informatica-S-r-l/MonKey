using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace MonKey.Spike;

/// <summary>
/// Pagina About: riquadro chiaro come la splash, sopra la tastiera velata, nella stessa finestra (non ruba il fuoco).
/// A sinistra MonKey (scritta, scimmietta, versione, licenza, indirizzo del codice sorgente); a destra i crediti
/// di componenti, dati e voci. ✓ arancione in basso a destra la chiude, al rilascio sullo stesso tasto.
/// </summary>
/// <remarks>
/// Si apre dalla scheda info della pagina opzioni e dal tasto info della splash. I testi completi delle licenze
/// stanno nella cartella Licenses accanto all'eseguibile: un componente nuovo va aggiunto lì e qui.
/// I testi della pagina sono contenuto (nomi, licenze), non comandi: i comandi restano simboli.
/// </remarks>
internal sealed class AboutView : Grid
{
    // Versione dell'eseguibile (<Version> nel .csproj), la stessa del setup e degli aggiornamenti.
    private static readonly string Version =
        (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 1, 0)).ToString(3);
    private const string SourceUrl = "https://github.com/Gea-Informatica-S-r-l/MonKey";

    // Dimensioni del riquadro rispetto alla finestra, e caratteri.
    private const double CardWidth = 0.75;
    private const double CardHeight = 0.86;
    private const double TextSize = 26;
    private const double HeadingSize = 22;
    private const double DoneIconSize = 48;

    private static readonly IBrush Dim = new SolidColorBrush(Color.FromArgb(0xC0, 0, 0, 0));
    private static readonly IBrush CardBackground = new SolidColorBrush(Color.FromRgb(0xFA, 0xF7, 0xF2));
    private static readonly IBrush Text = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A));
    private static readonly IBrush MutedText = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66));
    private static readonly IBrush HeadingText = new SolidColorBrush(Color.FromRgb(0x8A, 0x6A, 0x3A));
    private static readonly IBrush LinkText = new SolidColorBrush(Color.FromRgb(0x1F, 0x4E, 0x8C));
    private static readonly IBrush DoneBrush = new SolidColorBrush(Color.FromRgb(0xD9, 0x82, 0x2B));
    private static readonly IBrush PressedBorder = new SolidColorBrush(Color.FromRgb(0x1F, 0x4E, 0x8C));

    // Crediti: gruppo, poi righe "nome · licenza". Da tenere allineati con Licenses/README.md.
    private static readonly (string Heading, string[] Lines)[] Credits =
    [
        ("Componenti",
        [
            ".NET · MIT",
            "Avalonia · MIT",
            "ONNX Runtime · MIT",
            "Piper · GPL-3.0",
            "espeak-ng · GPL-3.0",
        ]),
        ("Dati",
        [
            "FrequencyWords di Hermit Dave, dai sottotitoli di OpenSubtitles 2018 · CC BY-SA 4.0",
            "Frasi di Tatoeba, © gli autori · CC BY 2.0 FR",
            "Parole bloccate inglesi, in parte da LDNOOBW · CC BY 4.0",
        ]),
        ("Voci",
        [
            "Serena, dataset committa/serena-synthetic-it-27h · CC BY 4.0",
            "Riccardo, M-AILABS Speech Dataset · licenza M-AILABS (tipo BSD)",
            "Cori, registrazioni LibriVox, modello di Bryce Beattie · pubblico dominio",
            "Joe, dataset OHF-Voice/voice-datasets · CC0",
        ]),
    ];

    public AboutView(Action close)
    {
        Background = Dim;   // copre la tastiera: i tocchi fuori dal ✓ non arrivano sotto
        double sideW = (1 - CardWidth) / 2, sideH = (1 - CardHeight) / 2;
        foreach (var w in new[] { sideW, CardWidth, sideW }) ColumnDefinitions.Add(new ColumnDefinition(w, GridUnitType.Star));
        foreach (var h in new[] { sideH, CardHeight, sideH }) RowDefinitions.Add(new RowDefinition(h, GridUnitType.Star));

        var columns = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1*,1.4*"),
            RowDefinitions = new RowDefinitions("*,Auto"),
            ColumnSpacing = 48,
            Margin = new Thickness(48, 40),
        };
        columns.Children.Add(LeftColumn());
        var right = RightColumn();
        SetColumn(right, 1);
        columns.Children.Add(right);
        var done = DoneKey(close);
        SetColumn(done, 1);
        SetRow(done, 1);
        columns.Children.Add(done);

        var card = new Border
        {
            Child = columns,
            Background = CardBackground,
            CornerRadius = new CornerRadius(24),
            BoxShadow = BoxShadows.Parse("0 8 32 0 #80000000"),
        };
        SetColumn(card, 1);
        SetRow(card, 1);
        Children.Add(card);

        PointerPressed += (_, e) => e.Handled = true;
        PointerReleased += (_, e) => e.Handled = true;
    }

    private static Control LeftColumn()
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(Picture("MonKeyName.png", 300));
        var monkey = Picture("Logo.png", 220);
        monkey.Margin = new Thickness(0, 16);
        panel.Children.Add(monkey);
        panel.Children.Add(Line($"Versione {Version} · prototipo", Text));
        panel.Children.Add(Line("Tastiera a schermo con tasti grandi, per chi ha difficoltà motorie", MutedText));
        panel.Children.Add(Spacer());
        panel.Children.Add(Line("Software libero, licenza GNU GPL-3.0", Text));
        panel.Children.Add(Line(SourceUrl, LinkText));
        panel.Children.Add(Line("© Gea Informatica S.r.l.", Text));
        panel.Children.Add(Spacer());
        panel.Children.Add(Line("Testi completi delle licenze nella cartella Licenses accanto al programma", MutedText));
        return panel;
    }

    private static Control RightColumn()
    {
        var panel = new StackPanel { Spacing = 6 };
        foreach (var (heading, lines) in Credits)
        {
            panel.Children.Add(new TextBlock
            {
                Text = heading,
                FontSize = HeadingSize,
                FontWeight = FontWeight.Medium,
                Foreground = HeadingText,
                Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 18, 0, 2),
            });
            foreach (var line in lines) panel.Children.Add(Line(line, Text));
        }
        return panel;
    }

    private static TextBlock Line(string text, IBrush foreground) => new()
    {
        Text = text,
        FontSize = TextSize,
        Foreground = foreground,
        TextWrapping = TextWrapping.Wrap,
    };

    private static Control Spacer() => new Border { Height = 12 };

    private static Image Picture(string asset, double maxWidth) => new()
    {
        Source = new Bitmap(AssetLoader.Open(new Uri($"avares://MonKey/Assets/{asset}"))),
        MaxWidth = maxWidth,
        HorizontalAlignment = HorizontalAlignment.Left,
        Stretch = Stretch.Uniform,
    };

    /// <summary>✓ arancione: parte al rilascio, solo se il dito si stacca sopra di esso (come i tasti).</summary>
    private static Border DoneKey(Action close)
    {
        var key = new Border
        {
            Width = 180,
            Height = 130,
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = DoneBrush,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(4),
            CornerRadius = new CornerRadius(18),
            Child = new TextBlock
            {
                Text = Icons.Check,
                FontFamily = Icons.Font,
                FontSize = DoneIconSize,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            },
        };
        IPointer? pressed = null;
        bool Inside(PointerEventArgs e) => new Rect(key.Bounds.Size).Contains(e.GetPosition(key));
        key.PointerPressed += (_, e) =>
        {
            pressed = e.Pointer;
            e.Pointer.Capture(key);
            key.BorderBrush = PressedBorder;
            e.Handled = true;
        };
        key.PointerMoved += (_, e) =>
        {
            if (e.Pointer == pressed) key.BorderBrush = Inside(e) ? PressedBorder : Brushes.Transparent;
        };
        key.PointerReleased += (_, e) =>
        {
            if (e.Pointer != pressed) return;
            pressed = null;
            bool inside = Inside(e);
            e.Pointer.Capture(null);
            key.BorderBrush = Brushes.Transparent;
            e.Handled = true;
            if (inside) close();
        };
        key.PointerCaptureLost += (_, e) =>
        {
            if (e.Pointer != pressed) return;
            pressed = null;
            key.BorderBrush = Brushes.Transparent;
        };
        return key;
    }
}
