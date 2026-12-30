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
/// Sopra i tasti c'è una barra bassa: suggerimenti sulle colonne 1-6, tasto della lingua sulla 7,
/// ⚙ e ✕ sulla 8. Nella pagina touchpad mette il touchpad sulle colonne 1-7.
/// </summary>
/// <remarks>
/// <para>
/// I tasti non sono pulsanti: il dito lo segue la vista intera, così chi appoggia la mano
/// nel punto sbagliato può correggere scivolando. Alla pressione si evidenzia il tasto sotto il dito,
/// l'evidenziazione segue il dito, e <b>al rilascio</b> parte il tasto evidenziato.
/// </para>
/// <para>
/// Nello spazio fra due tasti resta evidenziato l'ultimo (niente lampeggi); se il dito esce
/// dalla tastiera l'evidenziazione si spegne e al rilascio non parte niente: è il modo per annullare.
/// I tasti con pressione prolungata si riempiono dal basso mentre il dito ci resta sopra.
/// </para>
/// <para>
/// <b>Lente</b> (se accesa nella scheda tastiera delle opzioni): appena la mano tocca, la griglia dei tasti
/// si ingrandisce attorno al dito, così il tasto sotto il dito resta fermo e per passare al vicino serve
/// un movimento più ampio. Vicino ai bordi la griglia scorre. La barra in alto non si ingrandisce:
/// al posto del tasto della lingua, di ⚙ e di ✕ mostra un ✕ che annulla.
/// </para>
/// <para>
/// Con la lente accesa un tocco breve non scrive mai: chi la usa appoggia la mano con fatica. Il tasto si illumina solo dopo
/// <see cref="Settings.SteadyTime"/> di contatto ininterrotto, e parte solo dopo altrettanto distacco di tutta la mano.
/// Un distacco più breve continua lo stesso gesto, con la lente dov'era; un contatto più breve non cambia il tasto illuminato.
/// Vale per tutti i tasti, anche quelli della barra, su cui la lente non parte (suggerimenti, lingua), ma non nella pagina touchpad.
/// </para>
/// </remarks>
internal sealed class KeyboardView : Grid
{
    private const double KeyGap = 6;                                       // metà dello spazio fra due tasti

    // Lente: parte al primo contatto; se il gesto è cominciato sulla barra (suggerimenti, lingua) e il dito
    // scivola sui tasti, dopo quanto il dito fermo la fa partire, quanto può tremare restando "fermo",
    // in quanto tempo ingrandisce (quanto, lo sceglie la scheda tastiera delle opzioni: Settings.LensZooms),
    // fascia sui bordi che fa scorrere e velocità massima.
    private static readonly TimeSpan LensDelay = TimeSpan.FromMilliseconds(300);
    private const double LensStillTolerance = 12;                          // pixel
    private static readonly TimeSpan LensAnimation = TimeSpan.FromMilliseconds(150);
    private const double LensEdgeBand = 0.15;                              // frazione della larghezza / altezza
    private const double LensPanSpeed = 700;                               // pixel al secondo, sul bordo estremo

    // Con la lente, da quando ␣ o ⇄ si illumina a quando comincia il conteggio della pressione prolungata: vedere subito il
    // riempimento disorienta, e in questo tempo si può staccare con calma per un semplice tocco.
    private static readonly TimeSpan LensHoldDelay = TimeSpan.FromSeconds(1);

    private static readonly IBrush NormalBrush = Rgb(0x34, 0x3A, 0x46);
    private static readonly IBrush KeypadBrush = Rgb(0x26, 0x30, 0x44);
    private static readonly IBrush ToggleBrush = Rgb(0x1F, 0x4E, 0x8C);
    private static readonly IBrush OnceBrush = Rgb(0x2F, 0x6F, 0xD6);
    private static readonly IBrush LockedBrush = Rgb(0xD9, 0x82, 0x2B);
    private static readonly IBrush CancelBrush = Rgb(0x8C, 0x2A, 0x2A);
    private static readonly IBrush HighlightBrush = Rgb(0x5E, 0x6E, 0x8A);
    private static readonly IBrush HighlightBorderBrush = Rgb(0x8C, 0xC4, 0xFF);
    private static readonly IBrush HoldFillBrush = new SolidColorBrush(Color.FromArgb(0x90, 0x6F, 0xB4, 0xFF));
    private static readonly IBrush LightText = Rgb(0xEE, 0xEE, 0xEE);
    private static readonly IBrush SuggestionBrush = Rgb(0x26, 0x2C, 0x38);
    private static readonly IBrush DimText = Rgb(0x8A, 0x92, 0xA0);
    private static readonly IBrush VoiceStripBrush = Rgb(0x0F, 0x11, 0x15);
    private const double VoiceStripTextSize = 40;   // testo della striscia, con la barra all'altezza predefinita

    // Disegni sui tasti (mouse del touchpad): pulsante premuto arancione come il cursore virtuale,
    // margine fra il disegno e il bordo del tasto.
    private static readonly IBrush MouseButtonBrush = Rgb(0xFF, 0x8C, 0x00);
    private const double IconMargin = 22;
    // Icona nell'angolo dei tasti con una pressione prolungata (␣ frasi, ⇄ touchpad): dimensione e distanza dal bordo.
    private const double HoldGlyphSize = 30;
    private const double HoldGlyphMargin = 8;
    private const double LockSize = 44;   // lucchetto dei campi password, all'altezza predefinita della barra

    // Emoticon a colori: il carattere di Windows con i glifi colorati (su macOS sarà "Apple Color Emoji").
    private static readonly FontFamily EmojiFont = new("Segoe UI Emoji");
    private const double EmojiLineHeight = 1.4;   // altezza della riga rispetto alla dimensione del carattere
    private static readonly FontFamily IconFont = Icons.Font;

    private readonly KeyboardController controller;
    private readonly Settings settings;   // altezza della barra dei suggerimenti, lente
    private readonly Control touchpad;
    private readonly Control barButtons;
    private readonly Grid bar = Columns8();                            // barra in alto, mai ingrandita
    private readonly Panel viewport = new() { ClipToBounds = true };   // finestra sulla griglia dei tasti
    private readonly Grid keyGrid = Columns8();                        // la griglia 8 x 4, ingrandita dalla lente
    private KeyVisual cancelKey;   // si ricrea quando cambia l'altezza della barra
    private readonly List<KeyVisual> keys = new();
    private readonly DispatcherTimer tickTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch held = new();     // da quanto il dito è sul tasto con pressione prolungata
    private readonly Stopwatch still = new();    // da quanto il dito è fermo (per la lente)
    private readonly Stopwatch tickClock = new();
    private KeyVisual? current;        // tasto evidenziato
    private IPointer? activePointer;   // si segue un dito alla volta
    private bool longPressFired;       // dopo la pressione prolungata il dito è ignorato fino al rilascio
    // Gesto con la lente accesa: tempi di stabilità e tutti i contatti della mano, dal più vecchio, con la posizione nella vista.
    private bool steadyMode;           // deciso all'inizio del gesto
    private bool settled;              // il contatto seguito dura da almeno SteadyTime: illumina i tasti
    private readonly Stopwatch contact = new();   // da quanto dura il contatto seguito
    private readonly List<(IPointer Pointer, Point Position)> contacts = new();
    private readonly DispatcherTimer releaseTimer = new();
    private bool releasePending;       // mano staccata da meno di SteadyTime: il tasto non è ancora partito
    private bool renderQueued;
    private Control? passwordLock;      // lucchetto sopra i suggerimenti, visibile in un campo password
    private bool renderAfterGesture;   // il campo è cambiato col dito giù: si ridisegna quando si stacca

    // Stato della lente, in coordinate della finestra sui tasti: punto fisso, scorrimento, ingrandimento.
    private bool lensOn;
    private Point lensOrigin;
    private Vector lensPan;
    private double lensZoom = 1;
    private readonly Stopwatch lensGrow = new();
    private Point stillAnchor;         // dove il dito si è fermato
    private Point fingerInViewport;    // ultima posizione del dito
    private bool fingerInside;         // il dito è sopra la tastiera (barra compresa)

    private sealed record KeyVisual(KeyDef Def, Border Body, Border Fill, IBrush BaseBrush, bool InBar);

    /// <param name="barButtons">⚙ e ✕: nella barra in alto, colonna 8.</param>
    public KeyboardView(KeyboardController controller, Settings settings, Control touchpad, Control barButtons)
    {
        this.controller = controller;
        this.settings = settings;
        this.touchpad = touchpad;
        this.barButtons = barButtons;
        // Altezza della barra rispetto a una fila di tasti: è un'opzione, e cambia subito quando la si regola.
        RowDefinitions.Add(new RowDefinition(settings.SuggestionBarHeight, GridUnitType.Star));
        // La barra ha due file: la striscia del testo della modalità voce (alta 0 se non c'è) e i tasti.
        bar.RowDefinitions.Add(new RowDefinition(0, GridUnitType.Pixel));
        bar.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        settings.Changed += () =>
        {
            cancelKey = CreateCancelKey();   // i caratteri della barra seguono l'altezza
            QueueRender();
        };
        RowDefinitions.Add(new RowDefinition(4, GridUnitType.Star));
        for (int i = 0; i < 4; i++) keyGrid.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        keyGrid.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute);
        viewport.Children.Add(keyGrid);
        SetRow(viewport, 1);
        Children.Add(bar);
        Children.Add(viewport);
        Background = Brushes.Transparent;   // anche gli spazi fra i tasti ricevono il dito

        cancelKey = CreateCancelKey();

        // Il touchpad gestisce da sé i suoi eventi (Handled): qui arrivano solo quelli dei tasti.
        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble);
        // Anche Direct: un contatto annullato da Windows e non segnalato resterebbe "appoggiato" per sempre.
        AddHandler(PointerCaptureLostEvent, (_, e) => OnCaptureLost(e.Pointer),
            RoutingStrategies.Direct | RoutingStrategies.Bubble);
        tickTimer.Tick += (_, _) => OnTick();
        releaseTimer.Tick += (_, _) => { if (releasePending) FinishRelease(); };

        controller.State.Changed += QueueRender;
        controller.Typing.Changed += QueueRender;   // i suggerimenti cambiano a ogni lettera
        controller.Phrases.Changed += QueueRender;  // frasi modificate, ultime frasi dette nella barra
        controller.ProtectsPasswordChanged += OnPasswordProtection;
        controller.VoiceTextChanged += QueueRender; // la striscia della modalità voce
        Render();
    }

    /// <summary>Il ✕ che con la lente attiva prende il posto delle colonne 7-8 della barra.</summary>
    private KeyVisual CreateCancelKey()
    {
        var key = CreateKey(new KeyDef(KeyboardLayouts.SuggestionRow, KeyboardLayouts.LanguageColumn, 2, "✕", 56,
            () => { }, KeyStyle.Cancel));
        key.Body.IsVisible = false;
        return key;
    }

    private static Grid Columns8() => new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*") };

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
        if (steadyMode && !longPressFired && (activePointer != null || releasePending))
        {
            // I gesti con la lente durano a lungo: un ridisegno (es. cambio di finestra attiva) farebbe perdere il tasto.
            renderAfterGesture = true;
            return;
        }
        renderAfterGesture = false;
        SetCurrent(null);
        EndLens();
        keys.Clear();
        bar.Children.Clear();
        keyGrid.Children.Clear();

        // Con la striscia del testo la barra è alta il doppio: i tasti sotto si abbassano un po'.
        bool strip = KeyboardLayouts.ShowsVoiceStrip(controller.State);
        RowDefinitions[0].Height = new GridLength(settings.SuggestionBarHeight * (strip ? 2 : 1), GridUnitType.Star);
        bar.RowDefinitions[0].Height = strip ? new GridLength(1, GridUnitType.Star) : new GridLength(0, GridUnitType.Pixel);
        if (strip) bar.Children.Add(CreateVoiceStrip());

        SetColumn(barButtons, 7);
        SetRow(barButtons, 1);
        bar.Children.Add(barButtons);
        bar.Children.Add(cancelKey.Body);

        if (controller.State.Page == KeyboardPage.Touchpad)
        {
            touchpad.Margin = new Thickness(KeyGap);
            SetRow(touchpad, 0);
            SetRowSpan(touchpad, 4);
            SetColumn(touchpad, 0);
            SetColumnSpan(touchpad, 7);
            keyGrid.Children.Add(touchpad);
        }

        foreach (var def in KeyboardLayouts.Bar(controller).Concat(KeyboardLayouts.For(controller)))
        {
            var key = CreateKey(def);
            keys.Add(key);
            (key.InBar ? bar : keyGrid).Children.Add(key.Body);
        }

        passwordLock = CreatePasswordLock();   // per ultimo: copre i suggerimenti
        bar.Children.Add(passwordLock);
    }

    /// <summary>
    /// Il campo password può arrivare in qualsiasi momento, anche col dito giù: il lucchetto compare subito, ma ridisegnare
    /// farebbe perdere il tasto sotto il dito (e nella pagina touchpad il gesto in corso).
    /// </summary>
    private void OnPasswordProtection()
    {
        if (passwordLock != null) passwordLock.IsVisible = KeyboardLayouts.ShowsPasswordLock(controller);
        if (controller.State.Page is not (KeyboardPage.Letters or KeyboardPage.QuickSymbols)) return;   // niente suggerimenti
        if (activePointer != null || releasePending) renderAfterGesture = true;
        else QueueRender();
    }

    /// <summary>
    /// Il lucchetto al posto dei suggerimenti (colonne 1-6). È un segnale, non un tasto: toccarlo non fa niente,
    /// così un tocco sbagliato non toglie la protezione.
    /// </summary>
    private Control CreatePasswordLock()
    {
        var sign = new Border
        {
            Child = new TextBlock
            {
                Text = Icons.Lock,
                FontFamily = IconFont,
                FontSize = LockSize * settings.SuggestionBarHeight / Settings.DefaultSuggestionBarHeight,
                Foreground = MouseButtonBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            Background = VoiceStripBrush,
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
            IsVisible = KeyboardLayouts.ShowsPasswordLock(controller),
        };
        SetRow(sign, 1);
        SetColumnSpan(sign, KeyboardLayouts.LanguageColumn);
        return sign;
    }

    /// <summary>
    /// La striscia del testo della modalità voce, sulle colonne 1-7: ciò che ↵ farà dire, con il cursore arancione.
    /// Se il testo non ci sta se ne vede la fine. Non è un tasto: toccarla non fa niente.
    /// </summary>
    private Control CreateVoiceStrip()
    {
        double fontSize = VoiceStripTextSize * settings.SuggestionBarHeight / Settings.DefaultSuggestionBarHeight;
        var text = new TextBlock
        {
            FontSize = fontSize,
            Foreground = LightText,
            VerticalAlignment = VerticalAlignment.Center,
            Inlines = new InlineCollection
            {
                new Run(controller.VoiceText),
                new Run("|") { Foreground = LockedBrush, FontWeight = FontWeight.Light },
            },
        };
        var scroller = new ScrollViewer
        {
            Content = text,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            IsHitTestVisible = false,   // il dito lo segue la vista, non lo scorrimento
        };
        Dispatcher.UIThread.Post(scroller.ScrollToEnd, DispatcherPriority.Background);   // dopo la misura
        var strip = new Border
        {
            Child = scroller,
            Background = VoiceStripBrush,
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
            Padding = new Thickness(18, 0),
        };
        SetRow(strip, 0);
        SetColumnSpan(strip, 7);
        return strip;
    }

    private KeyVisual CreateKey(KeyDef def)
    {
        // Nella barra in alto i caratteri seguono l'altezza scelta (le dimensioni dei layout valgono per quella predefinita).
        double fontSize = def.Row < 0
            ? def.FontSize * settings.SuggestionBarHeight / Settings.DefaultSuggestionBarHeight
            : def.FontSize;
        var (background, foreground) = def.Style switch
        {
            KeyStyle.Keypad => (KeypadBrush, LightText),
            KeyStyle.Toggle => (ToggleBrush, Brushes.White),
            KeyStyle.ModifierOnce => (OnceBrush, Brushes.White),
            KeyStyle.ModifierLocked => (LockedBrush, Brushes.Black),
            KeyStyle.Suggestion => (SuggestionBrush, LightText),
            KeyStyle.Cancel => (CancelBrush, Brushes.White),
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
            FontSize = fontSize,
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
        else if (def.Glyph != null)
        {
            // Icona del carattere dei comandi, dopo l'etichetta se c'è ("ABC" + altoparlante).
            label.Inlines = new InlineCollection();
            if (def.Label.Length > 0) label.Inlines.Add(new Run(def.Label + " "));
            label.Inlines.Add(new Run(def.Glyph) { FontFamily = IconFont, FontWeight = FontWeight.Normal });
        }
        else label.Text = def.Label;
        var content = new Panel { IsHitTestVisible = false };
        content.Children.Add(fill);
        content.Children.Add(def.Icon == KeyIcon.None ? label : CreateIcon(def.Icon, foreground));
        if (def.HoldGlyph != null)
        {
            content.Children.Add(new TextBlock
            {
                Text = def.HoldGlyph,
                FontFamily = IconFont,
                FontSize = HoldGlyphSize,
                // Arancione come il cursore virtuale; nero sul tasto già arancione (␣ in modalità voce).
                Foreground = def.Style == KeyStyle.ModifierLocked ? Brushes.Black : MouseButtonBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(HoldGlyphMargin),
            });
        }

        var body = new Border
        {
            Child = content,
            Background = background,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(3),   // sempre 3: l'evidenziazione cambia solo il colore
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(KeyGap),
        };
        bool inBar = def.Row < 0;   // barra dei suggerimenti o striscia della modalità voce
        SetRow(body, inBar ? (def.Row == KeyboardLayouts.VoiceStripRow ? 0 : 1) : def.Row);
        SetColumn(body, def.Column);
        SetColumnSpan(body, def.Span);
        return new KeyVisual(def, body, fill, background, inBar);
    }

    /// <summary>
    /// Disegni vettoriali in un riquadro, ridimensionati sul tasto. Mouse (60 x 90): contorno, divisione
    /// dei due pulsanti e, in arancione come il cursore virtuale, il pulsante che il tasto preme.
    /// </summary>
    private static Control CreateIcon(KeyIcon icon, IBrush foreground)
    {
        var drawing = new Panel();
        drawing.Width = 60;
        drawing.Height = 90;
        var button = icon == KeyIcon.MouseRight
            ? "M32,7 A23,23 0 0 1 53,30 V35 H32 Z"
            : "M28,7 A23,23 0 0 0 7,30 V35 H28 Z";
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
        if (activePointer != null)
        {
            // Un secondo dito non conta; con la lente è un altro punto della mano: finché è giù, la mano non si è staccata.
            if (steadyMode && e.Pointer != activePointer)
            {
                SetContact(e.Pointer, e.GetPosition(this));
                e.Pointer.Capture(this);
                e.Handled = true;
            }
            return;
        }
        activePointer = e.Pointer;
        e.Pointer.Capture(this);
        e.Handled = true;
        if (!releasePending)
        {
            longPressFired = false;
            contacts.Clear();
            steadyMode = settings.LensOn && controller.State.Page != KeyboardPage.Touchpad;
            tickClock.Restart();
            tickTimer.Start();
        }
        releasePending = false;   // se la mano si era staccata per un attimo è lo stesso gesto, con la lente dov'era
        releaseTimer.Stop();
        if (steadyMode)
        {
            SetContact(e.Pointer, e.GetPosition(this));
            Follow(e.GetPosition(this));
            StartLensAtContact();
            return;
        }
        Locate(e.GetPosition(this));
        Highlight();
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        var position = e.GetPosition(this);
        if (contacts.Any(c => c.Pointer == e.Pointer)) SetContact(e.Pointer, position);
        if (e.Pointer != activePointer || longPressFired) return;
        Locate(position);
        if (!steadyMode || settled) Highlight();
        // Un movimento oltre la tolleranza fa ripartire l'attesa della lente da qui.
        if (!lensOn && Distance(fingerInViewport, stillAnchor) > LensStillTolerance)
        {
            stillAnchor = fingerInViewport;
            still.Restart();
        }
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        contacts.RemoveAll(c => c.Pointer == e.Pointer);
        if (e.Pointer != activePointer) return;
        e.Handled = true;
        // Il tempo può essere scaduto dopo l'ultimo battito del timer.
        if (steadyMode && !settled && !longPressFired && contact.Elapsed >= settings.SteadyTime) Settle();
        activePointer = null;      // prima di liberare il dito: la perdita della cattura non deve chiudere il gesto
        e.Pointer.Capture(null);
        if (FollowAnotherContact()) return;
        if (steadyMode && !longPressFired)
        {
            // Il tasto illuminato parte solo se la mano resta staccata per SteadyTime. Intanto tutto resta com'è
            // (evidenziazione, lente); la pressione prolungata si ferma.
            releasePending = true;
            held.Stop();
            releaseTimer.Interval = settings.SteadyTime;
            releaseTimer.Start();
            return;
        }
        FinishRelease();
    }

    /// <summary>Contatto annullato dal sistema: se era l'ultimo della mano il gesto finisce senza scrivere niente.</summary>
    private void OnCaptureLost(IPointer pointer)
    {
        contacts.RemoveAll(c => c.Pointer == pointer);
        if (pointer != activePointer) return;
        activePointer = null;
        if (!FollowAnotherContact()) EndGesture();
    }

    private void SetContact(IPointer pointer, Point position)
    {
        int index = contacts.FindIndex(c => c.Pointer == pointer);
        if (index < 0) contacts.Add((pointer, position));
        else contacts[index] = (pointer, position);
    }

    /// <summary>
    /// Il contatto seguito si è staccato ma la mano è ancora appoggiata: si segue l'ultimo punto arrivato,
    /// che deve stabilizzarsi a sua volta. Dopo una pressione prolungata si aspetta soltanto che si stacchi.
    /// </summary>
    private bool FollowAnotherContact()
    {
        if (contacts.Count == 0) return false;
        var next = contacts[^1];
        activePointer = next.Pointer;
        if (!longPressFired) Follow(next.Position);
        return true;
    }

    /// <summary>Con la lente: comincia un contatto, che per ora non illumina né cambia nessun tasto.</summary>
    private void Follow(Point position)
    {
        held.Stop();
        settled = false;
        contact.Restart();
        Locate(position);
    }

    /// <summary>Il contatto è durato abbastanza: da qui illumina il tasto sotto il dito e lo segue.</summary>
    private void Settle()
    {
        settled = true;
        stillAnchor = fingerInViewport;
        still.Restart();
        Highlight();
        if (current?.Def.LongPress != null) held.Start();   // stesso tasto di prima di un breve distacco: riprende
    }

    /// <summary>Il dito si è staccato davvero: parte il tasto evidenziato e il gesto finisce.</summary>
    private void FinishRelease()
    {
        releaseTimer.Stop();
        releasePending = false;
        var key = longPressFired ? null : current;
        EndGesture();
        key?.Def.Press();
    }

    private void EndGesture()
    {
        activePointer = null;
        contacts.Clear();
        settled = false;
        releasePending = false;
        releaseTimer.Stop();
        longPressFired = false;
        tickTimer.Stop();
        SetCurrent(null);
        EndLens();
        if (renderAfterGesture) QueueRender();
    }

    /// <summary>Annota dove sta il dito (in coordinate della vista).</summary>
    private void Locate(Point position)
    {
        fingerInViewport = position - viewport.Bounds.Position;
        fingerInside = new Rect(Bounds.Size).Contains(position);
    }

    /// <summary>Evidenzia il tasto sotto il dito.</summary>
    private void Highlight()
    {
        if (!fingerInside) SetCurrent(null);                // fuori dalla tastiera: annulla
        else if (KeyUnderFinger() is { } key) SetCurrent(key);   // sugli spazi resta l'ultimo
    }

    private KeyVisual? KeyUnderFinger() => KeyAt(fingerInViewport + viewport.Bounds.Position);

    /// <summary>Il tasto sotto il punto (in coordinate della barra), tenendo conto della lente.</summary>
    private KeyVisual? KeyAt(Point inBar)
    {
        if (lensOn)
        {
            // Con la lente, nella barra vale solo il ✕.
            if (inBar.Y < bar.Bounds.Height)
                return cancelKey.Body.Bounds.Contains(inBar) ? cancelKey : null;
        }
        else if (keys.FirstOrDefault(k => k.InBar && k.Body.Bounds.Contains(inBar)) is { } barKey)
            return barKey;

        var inGrid = ToGrid(fingerInViewport);
        return keys.FirstOrDefault(k => !k.InBar && k.Body.Bounds.Contains(inGrid));
    }

    /// <summary>Dal punto sullo schermo al punto sulla griglia non ingrandita.</summary>
    private Point ToGrid(Point inViewport) =>
        lensOrigin + (inViewport - lensOrigin - lensPan) / lensZoom;

    private static double Distance(Point a, Point b) => Math.Sqrt((a - b).X * (a - b).X + (a - b).Y * (a - b).Y);

    /// <summary>Ogni 16 ms durante il gesto: riempimento della pressione prolungata, stabilità, lente, scorrimento.</summary>
    private void OnTick()
    {
        double dt = tickClock.Elapsed.TotalSeconds;
        tickClock.Restart();
        UpdateHold();
        if (longPressFired || !steadyMode) return;

        if (activePointer != null && !settled && contact.Elapsed >= settings.SteadyTime) Settle();
        bool tracking = activePointer != null && settled;
        if (!lensOn) { if (tracking && ShouldStartLens()) StartLens(); return; }

        // Ingrandimento progressivo, che continua anche a mano staccata. Lo scorrimento, se il dito è nella fascia
        // di un bordo, solo a contatto stabile: prima la lente resta ferma dov'è.
        double grow = Math.Min(1, lensGrow.Elapsed / LensAnimation);
        lensZoom = 1 + (settings.LensZoom - 1) * (1 - (1 - grow) * (1 - grow));
        if (tracking) lensPan += EdgePush() * LensPanSpeed * dt;
        ApplyLens();
        // La griglia si è mossa sotto il dito fermo: il tasto sotto il dito può essere cambiato.
        if (tracking && fingerInside) Highlight();
    }

    /// <summary>
    /// La lente parte appena la mano tocca i tasti (non la barra), se un distacco breve
    /// non ha lasciato illuminato un tasto (la griglia non deve cambiare sotto una scelta già fatta).
    /// </summary>
    private void StartLensAtContact()
    {
        if (lensOn || current != null || !new Rect(viewport.Bounds.Size).Contains(fingerInViewport)) return;
        StartLens();
    }

    private bool ShouldStartLens() =>
        still.Elapsed >= LensDelay
        && new Rect(viewport.Bounds.Size).Contains(fingerInViewport)
        && current is { InBar: false };   // non sui tasti della barra

    private void StartLens()
    {
        lensOn = true;
        lensOrigin = fingerInViewport;   // il tasto sotto il dito resta fermo
        lensPan = default;
        lensZoom = 1;
        lensGrow.Restart();
        foreach (var k in keys.Where(k => k.InBar && k.Def.Column >= KeyboardLayouts.LanguageColumn)) k.Body.IsVisible = false;
        barButtons.IsVisible = false;
        cancelKey.Body.IsVisible = true;
    }

    private void EndLens()
    {
        if (!lensOn && lensZoom == 1) return;
        lensOn = false;
        lensZoom = 1;
        lensPan = default;
        keyGrid.RenderTransform = null;
        foreach (var k in keys.Where(k => k.InBar)) k.Body.IsVisible = true;
        barButtons.IsVisible = true;
        cancelKey.Body.IsVisible = false;
        cancelKey.Body.BorderBrush = Brushes.Transparent;
    }

    /// <summary>
    /// Direzione e forza dello scorrimento: da 0 al confine della fascia a 1 sul bordo.
    /// La griglia si sposta al contrario del dito, per mostrare i tasti oltre quel bordo.
    /// </summary>
    private Vector EdgePush()
    {
        var size = viewport.Bounds.Size;
        if (!new Rect(size).Contains(fingerInViewport)) return default;   // nella barra non si scorre
        double bandX = size.Width * LensEdgeBand, bandY = size.Height * LensEdgeBand;
        double x = fingerInViewport.X, y = fingerInViewport.Y;
        double px = x < bandX ? (bandX - x) / bandX : x > size.Width - bandX ? -(x - (size.Width - bandX)) / bandX : 0;
        double py = y < bandY ? (bandY - y) / bandY : y > size.Height - bandY ? -(y - (size.Height - bandY)) / bandY : 0;
        return new Vector(px, py);
    }

    /// <summary>Ingrandisce attorno al punto fisso, sposta dello scorrimento e non lascia mai vuoti ai bordi.</summary>
    private void ApplyLens()
    {
        var size = viewport.Bounds.Size;
        double z = lensZoom - 1;
        lensPan = new Vector(
            Math.Clamp(lensPan.X, -(size.Width - lensOrigin.X) * z, lensOrigin.X * z),
            Math.Clamp(lensPan.Y, -(size.Height - lensOrigin.Y) * z, lensOrigin.Y * z));
        keyGrid.RenderTransform = new MatrixTransform(
            Matrix.CreateTranslation(-lensOrigin.X, -lensOrigin.Y)
            * Matrix.CreateScale(lensZoom, lensZoom)
            * Matrix.CreateTranslation(lensOrigin.X + lensPan.X, lensOrigin.Y + lensPan.Y));
    }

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
        held.Reset();

        current = key;
        if (current == null) return;
        current.Body.Background = current.Def.Style is KeyStyle.Normal or KeyStyle.Suggestion or KeyStyle.Emoji
            ? HighlightBrush : current.BaseBrush;
        current.Body.BorderBrush = HighlightBorderBrush;
        if (current.Def.LongPress != null) held.Start();
    }

    private void UpdateHold()
    {
        if (current?.Def.LongPress is not { } longPress || !held.IsRunning) return;
        var elapsed = held.Elapsed - (steadyMode ? LensHoldDelay : TimeSpan.Zero);
        if (elapsed < TimeSpan.Zero) return;   // con la lente il riempimento comincia più tardi
        var progress = Math.Min(1.0, elapsed / settings.HoldTime);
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
