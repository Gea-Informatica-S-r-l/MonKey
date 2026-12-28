using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonKey.Spike.FirstRun;
using MonKey.Spike.Input;
using MonKey.Spike.Keyboard;
using MonKey.Spike.Native;
using MonKey.Spike.Phrases;
using MonKey.Spike.Prediction;
using MonKey.Spike.Speech;
using MonKey.Spike.Update;
using static MonKey.Spike.Native.Win32;

namespace MonKey.Spike;

/// <summary>
/// Finestra della tastiera: a tutto schermo sul monitor touch, sempre in primo piano
/// e soprattutto MAI attiva, così i tasti arrivano all'applicazione sull'altro schermo.
/// </summary>
internal sealed class KeyboardWindow : Window
{
    private readonly WindowsInputInjector injector = new();
    // ⚙ e ✕ nella barra in alto, metà della colonna 8 ciascuno: spazio fra i due e dai bordi (come fra i tasti),
    // dimensione dell'icona, colori (⚙ come i tasti, ✕ rosso come il Chiudi della conferma).
    private const double BarButtonGap = 6;
    private const double BarIconSize = 40;
    private static readonly IBrush CloseButtonBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0x30, 0x30));
    private static readonly IBrush KeyButtonBrush = new SolidColorBrush(Color.FromRgb(0x34, 0x3A, 0x46));   // come i tasti
    private readonly DispatcherTimer foregroundTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private IntPtr lastForeground;        // per azzerare i suggerimenti quando cambia la finestra attiva
    private readonly SplashView splash = new();
    private readonly Panel root = new();   // tastiera, e sopra di essa splash e conferma di chiusura
    private IntPtr hwnd;
    private SubclassProc? subclassProc;   // tenuto in un campo: il GC non deve raccoglierlo
    private readonly CursorOverlay overlay = new();
    private readonly VirtualCursor cursor;
    private readonly KeyboardController keys;
    private readonly Settings settings;   // opzioni dell'utente
    private readonly bool firstRun;       // ultimi passi del primo avvio (voce, fine) al posto della splash
    // La voce: file accanto all'eseguibile (voci in Voices/, espeak-ng-data/), caricata in sottofondo all'avvio.
    // Più, come ripiego, le voci di Windows (SAPI). Ogni motore ha la sua uscita audio.
    private readonly ISpeech speech = new CombinedSpeech(
        new PiperSpeech(
            Path.Combine(AppContext.BaseDirectory, "Voices"),
            Path.Combine(AppContext.BaseDirectory, "espeak-ng-data"),
            new WaveOutPlayer()),
        new SystemSpeech(new SapiSynthesizer("410"), new WaveOutPlayer(), "it"),
        new SystemSpeech(new SapiSynthesizer("809", "409"), new WaveOutPlayer(), "en"));
    private readonly PhraseBook phrases;   // frasi pronte
    private PixelRect appScreen;          // lo schermo delle applicazioni (non quello della tastiera)
    // Aggiornamenti da GitHub Releases (solo per MonKey installato dal setup); frecce ad anello arancioni su ⚙ se ce n'è uno.
    private readonly UpdateChecker updater = new(new WindowsInstallation());
    private readonly IPasswordFieldWatcher passwordFields = new WindowsPasswordFieldWatcher();   // lì niente apprendimento
    private readonly Control updateDot = OptionsView.Dot(OptionsView.BarBadgeSize);

    /// <param name="screenIndex">Schermo della tastiera dalla riga di comando; <c>null</c> = quello delle opzioni.</param>
    /// <param name="firstRun">Mostra i passi voce e fine del primo avvio invece della splash.</param>
    public KeyboardWindow(Settings settings, int? screenIndex, bool firstRun = false)
    {
        this.settings = settings;
        this.firstRun = firstRun;
        phrases = PhraseBook.Load(PhraseBook.DefaultPath, settings.InterfaceLanguage);
        Title = "MonKey";
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x22));

        cursor = new VirtualCursor(() => hwnd, overlay.MoveTo);
        // Predizione nella lingua di scrittura del tasto della barra; le altre lingue si caricano quando si scelgono.
        var predictor = new LanguagePredictor(settings.TypingLanguage);
        keys = new KeyboardController(injector, cursor, new KeyboardState(), predictor,
            phrases, speech, settings);
        cursor.Applied += keys.ResetTyping;   // un clic sposta il cursore di testo
        PlaceOnScreen(screenIndex);
        Content = BuildLayout();

        // Ultimo anello della catena di eventi: ogni tocco risulta gestito, così Avalonia
        // non lo passa a DefWindowProc e Windows non lo trasforma in mouse (che sposterebbe il cursore).
        AddHandler(PointerPressedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerMovedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, SwallowTouch, RoutingStrategies.Bubble, handledEventsToo: true);

        Opened += (_, _) =>
        {
            MakeNonActivating();
            WindowState = WindowState.FullScreen;

            // Il cursore virtuale parte al centro dello schermo delle applicazioni.
            cursor.Reset(new POINT { X = appScreen.Center.X, Y = appScreen.Center.Y });
            overlay.Show();
            foregroundTimer.Start();
            if (firstRun) ShowFirstRunVoice();
            else splash.Start();
            updater.Start(() => settings.CheckUpdates ?? updater.CheckByDefault);
        };
        splash.AboutRequested += OpenAbout;
        settings.AvailableVoices = language =>
            speech.Voices.Where(v => v.Language == language && v.Available).OrderBy(v => v.System).Select(v => v.Id);
        ApplySpeechSettings();
        settings.Changed += ApplySpeechSettings;
        settings.Changed += () =>
        {
            if (predictor.Language == settings.TypingLanguage) return;
            predictor.Language = settings.TypingLanguage;
            keys.Typing.Refresh();   // suggerimenti nella lingua nuova (o nessuno mentre carica)
        };
        predictor.Ready += keys.Typing.Refresh;
        // Lingua dell'interfaccia cambiata nelle opzioni: frasi di partenza nella lingua nuova, se non toccate.
        // (I testi seguono da soli: le pagine si ridisegnano; la voce passa a quella della lingua nuova.)
        var interfaceLanguage = settings.InterfaceLanguage;
        settings.Changed += () =>
        {
            if (interfaceLanguage == settings.InterfaceLanguage) return;
            phrases.ChangeLanguage(interfaceLanguage, settings.InterfaceLanguage);
            interfaceLanguage = settings.InterfaceLanguage;
        };

        keys.PhraseEditorRequested += OpenPhraseEditor;
        passwordFields.Changed += on => Dispatcher.UIThread.Post(() => keys.SetPasswordField(on));
        passwordFields.Start();
        updateDot.IsVisible = false;
        updater.Changed += () => updateDot.IsVisible = updater.HasNews;
        updater.SetupStarted += Close;   // il setup aggiorna e riapre MonKey

        Closed += (_, _) =>
        {
            passwordFields.Dispose();
            phraseEditor?.Close();
            keys.SavePrediction();
            speech.Dispose();
            overlay.Close();
        };
        foregroundTimer.Tick += (_, _) =>
        {
            // Cambio di finestra attiva: il testo dove si scrive è un altro, i suggerimenti ripartono.
            var foreground = GetForegroundWindow();
            if (foreground != lastForeground && foreground != hwnd)
            {
                lastForeground = foreground;
                keys.ResetTyping();
            }
        };
    }

    // Controllo: i tocchi non devono mai diventare mouse. Se succede, lo dice l'output di debug.
    private int promotedMouseMessages;

    private static void SwallowTouch(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse) e.Handled = true;
    }

    private void PlaceOnScreen(int? screenIndex)
    {
        var all = Screens.All;
        var target = screenIndex is int i && i >= 0 && i < all.Count
            ? all[i]
            : all.FirstOrDefault(s => Settings.ScreenKey(s.Bounds) == settings.KeyboardScreen)   // scelto al primo avvio
              ?? all.FirstOrDefault(s => !s.IsPrimary) ?? all[0];
        appScreen = (all.FirstOrDefault(s => s.Bounds != target.Bounds) ?? target).Bounds;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = target.Bounds.Position + new PixelPoint(40, 40);
        Width = 1000;
        Height = 700;
    }

    /// <summary>
    /// WS_EX_NOACTIVATE impedisce l'attivazione al clic; in più rispondiamo "non attivare"
    /// sia ai clic del mouse (WM_MOUSEACTIVATE) sia ai tocchi (WM_POINTERACTIVATE).
    /// </summary>
    private void MakeNonActivating()
    {
        hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero) return;

        var ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST));

        subclassProc = (h, msg, w, l, _, _) =>
        {
            if (msg is WM_MOUSEMOVE or WM_LBUTTONDOWN or WM_LBUTTONUP
                && (GetMessageExtraInfo().ToInt64() & SIGNATURE_MASK) == MI_WP_SIGNATURE)
                System.Diagnostics.Debug.WriteLine($"MonKey: tocco diventato mouse ({++promotedMouseMessages})");

            // Le finestre di MonKey stessa (la modifica delle frasi) non sono protette da WS_EX_NOACTIVATE: un tocco
            // sulla tastiera la attiva lo stesso e la finestra di prima perde il cursore di testo. Se succede, il
            // primo piano torna subito a quella finestra (Avalonia vi rimette il fuoco dov'era).
            if (msg == WM_ACTIVATE && (w.ToInt64() & 0xFFFF) != WA_INACTIVE && l != IntPtr.Zero)
            {
                var previous = l;
                Dispatcher.UIThread.Post(() => SetForegroundWindow(previous));
            }

            return msg switch
            {
                WM_MOUSEACTIVATE => new IntPtr(MA_NOACTIVATE),
                WM_POINTERACTIVATE => new IntPtr(PA_NOACTIVATE),
                _ => DefSubclassProc(h, msg, w, l),
            };
        };
        SetWindowSubclass(hwnd, subclassProc, (UIntPtr)1, UIntPtr.Zero);
    }

    private Control BuildLayout()
    {
        // Tutto lo schermo è la tastiera. La barra in alto la disegna la tastiera stessa:
        // suggerimenti sulle colonne 1-6, qui ⚙ (opzioni) e ✕ (chiudi) per la colonna 8.
        // Il touchpad lo mostra la tastiera (pressione prolungata su ⇄).
        var options = BarButton(Icons.Settings, KeyButtonBrush, updateDot);
        options.Click += (_, _) => OpenOptions();
        var exit = BarButton(Icons.Close, CloseButtonBrush);
        exit.Click += (_, _) => AskToClose();

        var barButtons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        Grid.SetColumn(exit, 1);
        barButtons.Children.Add(options);
        barButtons.Children.Add(exit);

        var touchpad = new TouchpadArea(injector, cursor);
        var keyboard = new KeyboardView(keys, settings, touchpad, barButtons) { Margin = new Thickness(6) };

        // La splash sta sopra la tastiera, nella stessa finestra (non attivante), e si toglie da sola.
        root.Children.Add(keyboard);
        if (!firstRun) root.Children.Add(splash);
        return root;
    }

    /// <summary>Pulsante della barra in alto con un'icona grande (⚙, ✕).</summary>
    private static Button BarButton(string icon, IBrush background, Control? badge = null)
    {
        var content = new Grid();
        content.Children.Add(new TextBlock
        {
            Text = icon,
            FontFamily = Icons.Font,
            FontSize = BarIconSize,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (badge != null) content.Children.Add(badge);
        var button = new Button
        {
            Content = content,
            Focusable = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            // Contenuto grande quanto il tasto: l'icona resta al centro, il segnale dell'aggiornamento va nell'angolo.
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(BarButtonGap),
            Background = background,
        };
        return button;
    }

    /// <summary>Voce, volume e velocità dalle opzioni alla voce (la voce nuova si carica in sottofondo).</summary>
    private void ApplySpeechSettings()
    {
        speech.Voice = settings.Voice;
        speech.Volume = (float)settings.Volume / Settings.MaxVolume;
        speech.Speed = (float)settings.Speed;
    }

    /// <summary>⚙: la pagina delle opzioni, sopra la tastiera nella stessa finestra.</summary>
    private void OpenOptions()
    {
        if (root.Children.OfType<OptionsView>().Any()) return;
        OptionsView? view = null;
        view = new OptionsView(settings, speech, () => root.Children.Remove(view!), () => OpenAbout(), SetupAgain, updater);
        root.Children.Add(view);
    }

    /// <summary>Primo avvio, passo 3: la scheda voce delle opzioni da sola; ✓ porta alla fine.</summary>
    private void ShowFirstRunVoice()
    {
        OptionsView? voice = null;
        voice = new OptionsView(settings, speech, () =>
        {
            speech.Stop();
            root.Children.Remove(voice!);
            ShowFirstRunReady();
        }, () => OpenAbout(), firstRun: true);
        root.Children.Add(voice);
    }

    /// <summary>Primo avvio, passo 4: "MonKey è pronto"; con ✓ la procedura è finita e non si ripete.</summary>
    private void ShowFirstRunReady()
    {
        ReadyView? ready = null;
        ready = new ReadyView(settings, () =>
        {
            root.Children.Remove(ready!);
            settings.FirstRunDone = true;
        });
        root.Children.Add(ready);
    }

    /// <summary>
    /// Tasto delle opzioni che rifà la procedura del primo avvio: MonKey riparte da capo, perché la scelta dello
    /// schermo vuole le sue finestre su tutti gli schermi prima della tastiera.
    /// </summary>
    private void SetupAgain()
    {
        settings.FirstRunDone = false;
        if (Environment.ProcessPath is { } exe)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        Close();
    }

    /// <summary>Pagina About, sopra tutto (anche sopra opzioni e splash); <paramref name="closed"/> alla chiusura.</summary>
    private void OpenAbout(Action? closed = null)
    {
        if (root.Children.OfType<AboutView>().Any()) return;
        AboutView? about = null;
        about = new AboutView(() =>
        {
            root.Children.Remove(about!);
            closed?.Invoke();
        });
        root.Children.Add(about);
    }

    private PhraseEditorWindow? phraseEditor;

    /// <summary>
    /// ✎ della pagina frasi: la finestra di modifica sullo schermo delle applicazioni (una sola), con una frase nuova
    /// nel gruppo scelto, pronta da scrivere.
    /// </summary>
    private void OpenPhraseEditor(int group)
    {
        if (phraseEditor != null)
        {
            phraseEditor.Activate();
            phraseEditor.StartNewPhrase(group);
            return;
        }
        phraseEditor = new PhraseEditorWindow(phrases, speech, appScreen, group);
        // Chiusa la finestra, Windows potrebbe attivare la tastiera (stesso programma): il primo piano torna
        // all'applicazione che lo aveva prima, dove l'utente stava scrivendo.
        var previousApp = GetForegroundWindow();
        phraseEditor.Closed += (_, _) =>
        {
            phraseEditor = null;
            if (previousApp != IntPtr.Zero && previousApp != hwnd) SetForegroundWindow(previousApp);
        };
        phraseEditor.Show();
    }

    /// <summary>✕: prima la conferma con due tasti grandi, sopra la tastiera.</summary>
    private void AskToClose()
    {
        if (root.Children.OfType<CloseConfirmView>().Any()) return;
        CloseConfirmView? confirm = null;
        confirm = new CloseConfirmView(Close, () => root.Children.Remove(confirm!));
        root.Children.Add(confirm);
    }
}
