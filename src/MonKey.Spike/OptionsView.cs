using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MonKey.Spike.Localization;
using MonKey.Spike.Speech;
using MonKey.Spike.Update;

namespace MonKey.Spike;

/// <summary>
/// Pagina delle opzioni (⚙ nella barra in alto): pannello che copre la tastiera, nella stessa finestra
/// (non ruba il fuoco), con la stessa griglia 8 × 4 sotto una striscia alta quanto la barra dei suggerimenti,
/// così ✓ cade esattamente dove sulla tastiera c'è ⇄.
/// </summary>
/// <remarks>
/// <para>
/// Colonna 1: due tab a sola icona (voce, tastiera) e info, che apre la pagina About; le frasi si modificano dalla pagina frasi (✎). Angolo in basso a destra: ✓ che chiude.
/// Niente parole sui comandi, così l'app si può tradurre.
/// </para>
/// <para>
/// I tasti si comportano come quelli della tastiera: si evidenzia il tasto sotto il dito, l'evidenziazione
/// segue il dito che scivola (negli spazi resta l'ultimo), al rilascio parte il tasto evidenziato;
/// trascinando il dito fuori dalla finestra non parte niente.
/// </para>
/// <para>
/// Schede pronte: voce (Serena / Riccardo, volume a gradini, velocità 0,8× / 1× / 1,25×, ▶ per provarla) e
/// tastiera (lente spenta o 1,5× / 2× / 2,5×; altezza della barra dei suggerimenti con − / +: la striscia in alto cambia insieme, con tre
/// suggerimenti d'esempio).
/// </para>
/// </remarks>
internal sealed class OptionsView : Grid
{
    private const double KeyGap = 6;            // metà dello spazio fra due tasti, come sulla tastiera
    private const double TabIconSize = 52;
    private const double ActionIconSize = 56;   // ✓, −, +
    private const double SampleSize = 34;       // suggerimenti d'esempio, all'altezza predefinita della barra
    private const string SampleWord = "Abc";    // non una parola: niente da tradurre
    private const double VoiceNameSize = 40;
    private const double SpeedSize = 40;
    private const double VersionSize = 36;
    public const double BadgeSize = 40;          // segnale dell'aggiornamento sulla scheda sistema
    public const double BarBadgeSize = 28;       // lo stesso su ⚙ nella barra
    private const double CaptionSize = 22;       // testi guida
    private const double CaptionGap = 10;        // fra testo guida e icona
    // I testi guida sopra le icone (in maiuscolo) stanno in Localization/Strings.cs, nella lingua dell'interfaccia.
    private static Strings S => Strings.Current;

    // Frase della prova della voce, nella lingua della voce. È contenuto, non un comando.
    private static readonly Dictionary<string, string> TrySentences = new()
    {
        ["it"] = "Ciao, questa è la mia voce.",
        ["en"] = "Hello, this is my voice.",
    };

    private static readonly IBrush PanelBrush = Rgb(0x18, 0x1B, 0x22);       // come lo sfondo della finestra
    private static readonly IBrush KeyBrush = Rgb(0x34, 0x3A, 0x46);
    private static readonly IBrush SelectedTabBrush = Rgb(0x1F, 0x4E, 0x8C);
    private static readonly IBrush SelectedChoiceBrush = Rgb(0x2F, 0x6F, 0xD6);   // voce e velocità scelte
    private static readonly IBrush DoneBrush = Rgb(0xD9, 0x82, 0x2B);        // arancione come i tasti bloccati
    private static readonly IBrush HighlightBrush = Rgb(0x5E, 0x6E, 0x8A);
    private static readonly IBrush HighlightBorderBrush = Rgb(0x8C, 0xC4, 0xFF);
    private static readonly IBrush SuggestionBrush = Rgb(0x26, 0x2C, 0x38);
    private static readonly IBrush StepOnBrush = Rgb(0xD9, 0x82, 0x2B);
    private static readonly IBrush StepOffBrush = Rgb(0x4A, 0x51, 0x60);
    private static readonly IBrush LightText = Rgb(0xEE, 0xEE, 0xEE);
    private static readonly IBrush DimText = Rgb(0x8A, 0x92, 0xA0);

    private enum Tab { Voice, Keyboard, System }

    private sealed record OptionKey(Border Body, IBrush BaseBrush, Action Action);

    private readonly Settings settings;
    private readonly ISpeech speech;
    private readonly Action close;
    private readonly Action openAbout;
    private readonly Action? setupAgain;
    private readonly UpdateChecker? updater;
    private readonly bool firstRun;
    private readonly List<OptionKey> keys = new();
    private Tab tab = Tab.Voice;
    private OptionKey? current;       // tasto evidenziato
    private IPointer? activePointer;  // si segue un dito alla volta

    /// <param name="close">✓: chiude le opzioni (nel primo avvio: passo successivo).</param>
    /// <param name="setupAgain">Tasto della scheda sistema che rifà la procedura del primo avvio.</param>
    /// <param name="updater">Aggiornamenti per la scheda sistema; <c>null</c> = senza scheda sistema.</param>
    /// <param name="firstRun">Passo voce del primo avvio: solo la scheda voce, senza tab né info.</param>
    public OptionsView(Settings settings, ISpeech speech, Action close, Action openAbout,
        Action? setupAgain = null, UpdateChecker? updater = null, bool firstRun = false)
    {
        this.settings = settings;
        this.speech = speech;
        this.close = close;
        this.openAbout = openAbout;
        this.setupAgain = setupAgain;
        this.updater = updater;
        this.firstRun = firstRun;
        Background = PanelBrush;   // copre la tastiera: nessun tocco arriva sotto
        Margin = new Thickness(6);
        ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*,*,*");

        AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Bubble);
        AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Bubble);
        AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Bubble);
        AddHandler(PointerCaptureLostEvent, (_, e) => { if (e.Pointer == activePointer) EndGesture(); },
            RoutingStrategies.Bubble);

        settings.Changed += Build;
        if (updater != null) updater.Changed += Build;
        DetachedFromVisualTree += (_, _) =>
        {
            settings.Changed -= Build;
            if (updater != null) updater.Changed -= Build;
        };
        Build();
    }

    // --- Disegno ------------------------------------------------------------

    private void Build()
    {
        current = null;
        keys.Clear();
        Children.Clear();
        RowDefinitions.Clear();
        RowDefinitions.Add(new RowDefinition(settings.SuggestionBarHeight, GridUnitType.Star));
        for (int i = 0; i < 4; i++) RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));

        // Striscia in alto: l'icona delle opzioni, e sulla scheda tastiera l'anteprima della barra.
        var header = IconText(Icons.Settings, 24 * settings.SuggestionBarHeight / Settings.DefaultSuggestionBarHeight, DimText);
        header.HorizontalAlignment = HorizontalAlignment.Left;
        header.Margin = new Thickness(KeyGap * 3, 0, 0, 0);
        Place(header, 0, 7, 1);

        if (firstRun)
            Place(Cap(S.Voice, IconText(Icons.Volume, TabIconSize, DimText), DimText), 1, 0, 1);   // solo per dire di che passo si tratta
        else
        {
            AddTab(Tab.Voice, Icons.Volume, S.Voice, 1);
            AddTab(Tab.Keyboard, Icons.Keyboard, S.Keyboard, 2);
            // Info non è una scheda: apre la pagina About sopra le opzioni.
            AddKey(Cap(S.Info, IconText(Icons.Info, TabIconSize, LightText)), KeyBrush, openAbout, 3, 0);
            if (updater != null) AddSystemTab();
        }

        if (tab == Tab.Voice) BuildVoiceTab();
        if (tab == Tab.Keyboard) BuildKeyboardTab();
        if (tab == Tab.System) BuildSystemTab();

        AddKey(Cap(firstRun ? S.Next : S.Done, IconText(Icons.Check, ActionIconSize, Brushes.Black), Brushes.Black), DoneBrush, close, 4, 7);
    }

    /// <summary>Scheda sistema, in basso nella colonna 1, con le frecce ad anello arancioni se c'è un aggiornamento.</summary>
    private void AddSystemTab()
    {
        var content = new Grid();
        content.Children.Add(Cap(S.System, IconText(Icons.System, TabIconSize, LightText)));
        if (updater!.HasNews) content.Children.Add(Dot());
        AddKey(content, tab == Tab.System ? SelectedTabBrush : KeyBrush, () => { tab = Tab.System; Build(); }, 4, 0);
    }

    /// <summary>
    /// Segnale dell'aggiornamento: cerchio arancione con due frecce ad anello, nell'angolo in alto a destra del tasto,
    /// lontano dall'icona al centro.
    /// </summary>
    public static Control Dot(double size = BadgeSize) => new Border
    {
        Width = size,
        Height = size,
        CornerRadius = new CornerRadius(size / 2),
        Background = DoneBrush,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(size / 5),
        IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = Icons.Sync,
            FontFamily = Icons.Font,
            FontSize = size * 0.6,
            Foreground = Brushes.Black,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    /// <summary>
    /// Sistema: ↻ che rifà il primo avvio; controllo automatico degli aggiornamenti sì / no; versione installata e,
    /// accanto, il tasto dell'aggiornamento (cerca, versione nuova da installare, scaricamento, controllo, errore);
    /// lingua dell'interfaccia, un tasto per lingua col suo nome scritto nella lingua stessa.
    /// Per MonKey non installato dal setup (sviluppo) gli aggiornamenti sono grigi.
    /// </summary>
    private void BuildSystemTab()
    {
        var u = updater!;
        BuildLanguageRow();
        Place(Cap(S.SetupRow, IconText(Icons.Refresh, ActionIconSize, DimText), DimText), 1, 1, 1);
        if (setupAgain != null)
            AddKey(Cap(S.SetupAgain, IconText(Icons.Refresh, ActionIconSize, LightText)), KeyBrush, setupAgain, 1, 2, 2);

        Place(Cap(S.AutoCheck, IconText(Icons.Globe, ActionIconSize, DimText), DimText), 2, 1, 1);
        bool check = settings.CheckUpdates ?? u.CheckByDefault;
        if (u.Enabled)
        {
            AddKey(Cap(S.On, IconText(Icons.Check, ActionIconSize, LightText)), check ? SelectedChoiceBrush : KeyBrush,
                () => settings.CheckUpdates = true, 2, 2, 2);
            AddKey(Cap(S.Off, IconText(Icons.Close, ActionIconSize, LightText)), !check ? SelectedChoiceBrush : KeyBrush,
                () => settings.CheckUpdates = false, 2, 4, 2);
        }
        else
        {
            Place(Body(Cap(S.On, IconText(Icons.Check, ActionIconSize, DimText), DimText), SuggestionBrush), 2, 2, 2);
            Place(Body(Cap(S.Off, IconText(Icons.Close, ActionIconSize, DimText), DimText), SuggestionBrush), 2, 4, 2);
        }

        Place(Cap(S.Version, IconText(Icons.Tag, ActionIconSize, DimText), DimText), 3, 1, 1);
        Place(Body(Cap(S.Installed, Label(u.CurrentVersion.ToString(3), VersionSize, LightText)), SuggestionBrush), 3, 2, 2);
        if (!u.Enabled) return;
        if (u.AvailableVersion != null) Place(IconText(Icons.Forward, ActionIconSize, DimText), 3, 4, 1);
        var newVersion = u.AvailableVersion?.ToString(3) ?? "";
        switch (u.State)
        {
            case UpdateState.Available:
                AddKey(Cap(S.Update, IconWithText(Icons.Download, newVersion, Brushes.Black), Brushes.Black), DoneBrush, () => _ = u.InstallAsync(), 3, 5, 2);
                break;
            case UpdateState.Failed when u.AvailableVersion != null:
                AddKey(Cap(S.Retry, IconWithText(Icons.Warning, newVersion, Brushes.Black), Brushes.Black), DoneBrush, () => _ = u.InstallAsync(), 3, 5, 2);
                break;
            case UpdateState.Downloading:
                Place(Body(Cap(S.Downloading, ProgressFill(u.Progress)), SuggestionBrush), 3, 5, 2);
                break;
            case UpdateState.Verifying:
                Place(Body(Cap(S.Verifying, IconText(Icons.Shield, ActionIconSize, LightText)), SuggestionBrush), 3, 5, 2);
                break;
            case UpdateState.Checking:
                Place(Body(Cap(S.Searching, Label("…", VersionSize, LightText)), SuggestionBrush), 3, 5, 2);
                break;
            default:   // mai controllato, già aggiornato, controllo non riuscito: un tocco cerca adesso
                var icon = u.State switch { UpdateState.UpToDate => Icons.Check, UpdateState.Failed => Icons.Warning, _ => Icons.Search };
                var caption = u.State switch { UpdateState.UpToDate => S.UpToDate, UpdateState.Failed => S.Retry, _ => S.Search };
                AddKey(Cap(caption, IconText(icon, ActionIconSize, LightText)), KeyBrush, () => _ = u.CheckAsync(), 3, 5, 2);
                break;
        }
    }

    /// <summary>Fila 4 della scheda sistema: lingua dell'interfaccia (testi, frasi di partenza, voce).</summary>
    private void BuildLanguageRow()
    {
        Place(Cap(S.Language, IconText(Icons.Locale, ActionIconSize, DimText), DimText), 4, 1, 1);
        int column = 2;
        foreach (var language in Strings.All)
        {
            var code = language.Code;
            AddKey(Cap(code.ToUpperInvariant(), Label(language.NativeName, VoiceNameSize, LightText)),
                settings.InterfaceLanguage == code ? SelectedChoiceBrush : KeyBrush, () => settings.InterfaceLanguage = code, 4, column, 2);
            column += 2;
        }
    }

    /// <summary>Icona e testo affiancati (es. freccia giù e numero di versione).</summary>
    private static TextBlock IconWithText(string icon, string text, IBrush foreground)
    {
        var label = Label("", VersionSize, foreground);
        label.Inlines!.Add(new Run(icon) { FontFamily = Icons.Font });
        label.Inlines.Add(new Run("  " + text));
        return label;
    }

    /// <summary>Scaricamento: il tasto si riempie da sinistra, con la percentuale.</summary>
    private static Control ProgressFill(double progress)
    {
        var grid = new Grid { Height = ActionIconSize, Margin = new Thickness(12, 0), ColumnDefinitions = new ColumnDefinitions($"{Math.Max(progress, 0.001).ToString(System.Globalization.CultureInfo.InvariantCulture)}*,{Math.Max(1 - progress, 0.001).ToString(System.Globalization.CultureInfo.InvariantCulture)}*") };
        grid.Children.Add(new Border { Background = StepOnBrush, CornerRadius = new CornerRadius(10) });
        var percent = Label($"{(int)(progress * 100)}%", VersionSize, LightText);
        SetColumnSpan(percent, 2);
        grid.Children.Add(percent);
        return grid;
    }

    private void AddTab(Tab which, string icon, string caption, int row) =>
        AddKey(Cap(caption, IconText(icon, TabIconSize, LightText)), which == tab ? SelectedTabBrush : KeyBrush,
            () => { tab = which; Build(); }, row, 0);

    /// <summary>
    /// Voce: le due voci Piper (una voce senza i suoi file è grigia e non si sceglie) e le voci del sistema in una casella, volume con − / + e gradini,
    /// velocità fra tre scelte, ▶ che legge una frase di prova. La colonna 2 ha le icone di ogni riga.
    /// </summary>
    private void BuildVoiceTab()
    {
        // Le voci della lingua in cui la voce parla adesso; la sigla della lingua sopra l'icona della riga.
        var language = settings.VoiceLanguage;
        Place(Cap(language.ToUpperInvariant(), IconText(Icons.Contact, ActionIconSize, DimText), DimText), 1, 1, 1);
        int column = 2;
        foreach (var v in speech.Voices.Where(v => !v.System && v.Language == language))
        {
            var name = Label(v.Name, VoiceNameSize, v.Available ? LightText : DimText);
            if (v.Available)
                AddKey(name, v.Id == settings.Voice ? SelectedChoiceBrush : KeyBrush, () => settings.SetVoice(language, v.Id), 1, column, 2);
            else
                Place(Body(name, SuggestionBrush), 1, column, 2);
            column += 2;
        }
        AddSystemVoiceKey(column);

        Place(Cap(S.Volume, IconText(Icons.Volume, ActionIconSize, DimText), DimText), 2, 1, 1);
        AddKey(Cap(S.Quieter, IconText(Icons.Remove, ActionIconSize, LightText)), KeyBrush, () => settings.Volume--, 2, 2);
        Place(Body(Steps(Settings.MinVolume, Settings.MaxVolume, 1, settings.Volume), SuggestionBrush), 2, 3, 4);
        AddKey(Cap(S.Louder, IconText(Icons.Add, ActionIconSize, LightText)), KeyBrush, () => settings.Volume++, 2, 7);

        Place(Cap(S.Speed, IconText(Icons.Speed, ActionIconSize, DimText), DimText), 3, 1, 1);
        column = 2;
        foreach (var s in Settings.SpeedChoices)
        {
            AddKey(Label(s.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture) + "×", SpeedSize, LightText),
                s == settings.Speed ? SelectedChoiceBrush : KeyBrush, () => settings.Speed = s, 3, column);
            column++;
        }
        AddKey(Cap(S.Try, IconText(Icons.Play, ActionIconSize, LightText)), KeyBrush,
            () => speech.Speak(TrySentences.GetValueOrDefault(language) ?? TrySentences["it"]), 3, 5, 3);

        // La voce segue la lingua della tastiera (tasto della barra) sì / no, come il controllo degli aggiornamenti.
        if (firstRun) return;
        Place(Cap(S.FollowTyping, IconText(Icons.Language, ActionIconSize, DimText), DimText), 4, 1, 1);
        AddKey(Cap(S.On, IconText(Icons.Check, ActionIconSize, LightText)), settings.VoiceFollowsTyping ? SelectedChoiceBrush : KeyBrush,
            () => settings.VoiceFollowsTyping = true, 4, 2, 2);
        AddKey(Cap(S.Off, IconText(Icons.Close, ActionIconSize, LightText)), !settings.VoiceFollowsTyping ? SelectedChoiceBrush : KeyBrush,
            () => settings.VoiceFollowsTyping = false, 4, 4, 2);
    }

    /// <summary>
    /// Voci del sistema operativo in una casella: icona del computer e nome della voce. Il primo tocco sceglie
    /// la prima, i successivi passano alla seguente. Grigia se il sistema non ha voci nella lingua.
    /// </summary>
    private void AddSystemVoiceKey(int column)
    {
        var language = settings.VoiceLanguage;
        var voices = speech.Voices.Where(v => v.System && v.Language == language).ToList();
        int selected = voices.FindIndex(v => v.Id == settings.Voice);
        var name = voices.Count == 0 ? "" : voices[Math.Max(selected, 0)].Name;
        var label = new TextBlock
        {
            FontSize = VoiceNameSize,
            FontWeight = FontWeight.Medium,
            Foreground = voices.Count == 0 ? DimText : LightText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false,
        };
        label.Inlines!.Add(new Run(Icons.Computer) { FontFamily = Icons.Font });
        if (name.Length > 0) label.Inlines.Add(new Run("  " + name));
        if (voices.Count == 0)
            Place(Body(Cap(S.WindowsVoice, label, DimText), SuggestionBrush), 1, column, 2);
        else
            AddKey(Cap(S.WindowsVoice, label), selected >= 0 ? SelectedChoiceBrush : KeyBrush,
                () => settings.SetVoice(language, voices[(selected + 1) % voices.Count].Id), 1, column, 2);
    }

    /// <summary>
    /// Altezza della barra dei suggerimenti: − / + e una barra a gradini; la striscia in alto fa da anteprima.
    /// Lente: spenta (✕) o uno degli ingrandimenti, come le velocità della voce; se è accesa, in fondo compare
    /// il tempo di stabilità della mano, con − / + e una barra a gradini.
    /// </summary>
    private void BuildKeyboardTab()
    {
        double scale = settings.SuggestionBarHeight / Settings.DefaultSuggestionBarHeight;
        for (int slot = 0; slot < 3; slot++)
            Place(Body(Label(SampleWord, SampleSize * scale, LightText), SuggestionBrush), 0, slot * 2, 2);

        var arrow = Label("↕", ActionIconSize, DimText);
        Place(Cap(S.Bar, arrow, DimText), 1, 1, 1);

        AddKey(Cap(S.Lower, IconText(Icons.Remove, ActionIconSize, LightText)), KeyBrush,
            () => settings.SuggestionBarHeight -= Settings.SuggestionBarHeightStep, 1, 2);
        Place(Body(Steps(Settings.MinSuggestionBarHeight, Settings.MaxSuggestionBarHeight,
            Settings.SuggestionBarHeightStep, settings.SuggestionBarHeight), SuggestionBrush), 1, 3, 4);
        AddKey(Cap(S.Higher, IconText(Icons.Add, ActionIconSize, LightText)), KeyBrush,
            () => settings.SuggestionBarHeight += Settings.SuggestionBarHeightStep, 1, 7);

        Place(Cap(S.Lens, IconText(Icons.Zoom, ActionIconSize, DimText), DimText), 2, 1, 1);
        AddKey(Cap(S.Off, IconText(Icons.Close, ActionIconSize, LightText)), !settings.LensOn ? SelectedChoiceBrush : KeyBrush,
            () => settings.LensLevel = 0, 2, 2);
        for (int level = 1; level <= Settings.LensZooms.Count; level++)
        {
            int chosen = level;
            AddKey(Label(Settings.LensZooms[level - 1].ToString("0.#", System.Globalization.CultureInfo.CurrentCulture) + "×", SpeedSize, LightText),
                settings.LensLevel == level ? SelectedChoiceBrush : KeyBrush, () => settings.LensLevel = chosen, 2, 2 + level);
        }

        // Quanto tenere premuti ␣ (frasi) e ⇄ (touchpad): con la lente accesa si propongono tempi più lunghi.
        Place(Cap(S.Hold, IconText(Icons.Clock, ActionIconSize, DimText), DimText), 3, 1, 1);
        for (int level = 0; level < settings.HoldChoices.Count; level++)
        {
            int chosen = level;
            AddKey(Label(settings.HoldChoices[level].ToString("0.0", S.Culture) + " s", SpeedSize, LightText),
                settings.HoldLevel == level ? SelectedChoiceBrush : KeyBrush, () => settings.HoldLevel = chosen, 3, 2 + level);
        }

        // Tempo di stabilità: solo con la lente accesa. Il predefinito è il gradino centrale.
        if (!settings.LensOn) return;
        Place(Cap(S.Steady, IconText(Icons.Touch, ActionIconSize, DimText), DimText), 4, 1, 1);
        AddKey(Cap(S.Shorter, IconText(Icons.Remove, ActionIconSize, LightText)), KeyBrush, () => settings.SteadyLevel--, 4, 2);
        var seconds = settings.SteadyTime.TotalSeconds.ToString("0.00", S.Culture) + " s";
        var gauge = new StackPanel { Spacing = CaptionGap, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        gauge.Children.Add(Label(seconds, SpeedSize, LightText));
        gauge.Children.Add(Steps(0, Settings.SteadyTimes.Count - 1, 1, settings.SteadyLevel));
        Place(Body(gauge, SuggestionBrush), 4, 3, 3);
        AddKey(Cap(S.Longer, IconText(Icons.Add, ActionIconSize, LightText)), KeyBrush, () => settings.SteadyLevel++, 4, 6);
    }

    /// <summary>Barra a gradini: accesi fino al valore attuale.</summary>
    private static Control Steps(double min, double max, double step, double value)
    {
        int count = (int)Math.Round((max - min) / step) + 1;
        int on = (int)Math.Round((value - min) / step) + 1;
        var row = new Grid { Margin = new Thickness(18, 0), VerticalAlignment = VerticalAlignment.Center, Height = 36 };
        for (int i = 0; i < count; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            var cell = new Border
            {
                Background = i < on ? StepOnBrush : StepOffBrush,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(2, 0),
            };
            SetColumn(cell, i);
            row.Children.Add(cell);
        }
        return row;
    }

    /// <summary>Testo guida in maiuscolo sopra il contenuto di un tasto o di una riga (icona, nome, barra).</summary>
    private static Control Cap(string caption, Control content, IBrush? foreground = null)
    {
        var panel = new StackPanel
        {
            Spacing = CaptionGap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(KeyGap, 0),
            IsHitTestVisible = false,
        };
        panel.Children.Add(new TextBlock
        {
            Text = caption.ToUpper(S.Culture),
            FontSize = CaptionSize,
            FontWeight = FontWeight.Medium,
            Foreground = foreground ?? LightText,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(content);
        return panel;
    }

    private void AddKey(Control content, IBrush brush, Action action, int row, int column, int span = 1)
    {
        var body = Body(content, brush);
        Place(body, row, column, span);
        keys.Add(new OptionKey(body, brush, action));
    }

    private static Border Body(Control content, IBrush brush) => new()
    {
        Child = content,
        Background = brush,
        BorderBrush = Brushes.Transparent,
        BorderThickness = new Thickness(3),   // sempre 3: l'evidenziazione cambia solo il colore
        CornerRadius = new CornerRadius(14),
        Margin = new Thickness(KeyGap),
    };

    private void Place(Control control, int row, int column, int span)
    {
        SetRow(control, row);
        SetColumn(control, column);
        SetColumnSpan(control, span);
        Children.Add(control);
    }

    private static TextBlock IconText(string icon, double size, IBrush foreground)
    {
        var text = Label(icon, size, foreground);
        text.FontFamily = Icons.Font;
        return text;
    }

    private static TextBlock Label(string text, double size, IBrush foreground) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = FontWeight.Medium,
        Foreground = foreground,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    // --- Dito ---------------------------------------------------------------

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        if (activePointer != null) return;
        activePointer = e.Pointer;
        e.Pointer.Capture(this);
        SetCurrent(KeyAt(e.GetPosition(this)));
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer) return;
        e.Handled = true;
        var p = e.GetPosition(this);
        if (!new Rect(Bounds.Size).Contains(p)) SetCurrent(null);           // fuori: annullato
        else if (KeyAt(p) is { } key) SetCurrent(key);                      // negli spazi resta l'ultimo
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer) return;
        e.Handled = true;
        var key = current;
        e.Pointer.Capture(null);
        EndGesture();
        key?.Action();
    }

    private void EndGesture()
    {
        activePointer = null;
        SetCurrent(null);
    }

    private OptionKey? KeyAt(Point p) => keys.FirstOrDefault(k => k.Body.Bounds.Contains(p));

    private void SetCurrent(OptionKey? key)
    {
        if (key == current) return;
        if (current != null)
        {
            current.Body.Background = current.BaseBrush;
            current.Body.BorderBrush = Brushes.Transparent;
        }
        current = key;
        if (current == null) return;
        // I tasti colorati (tab e scelte selezionate, ✓) restano del loro colore: cambia solo il bordo.
        if (current.BaseBrush == KeyBrush) current.Body.Background = HighlightBrush;
        current.Body.BorderBrush = HighlightBorderBrush;
    }

    private static IBrush Rgb(byte r, byte g, byte b) => new SolidColorBrush(Color.FromRgb(r, g, b));
}
