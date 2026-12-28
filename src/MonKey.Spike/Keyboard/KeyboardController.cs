using System.Globalization;
using MonKey.Spike.Input;
using MonKey.Spike.Phrases;
using MonKey.Spike.Prediction;
using MonKey.Spike.Speech;

namespace MonKey.Spike.Keyboard;

/// <summary>
/// Un suggerimento: la parola da mostrare, quanti caratteri iniziali sono già scritti (in grigio)
/// e quanti caratteri scritti vanno cancellati prima di completarla (correzioni come "perche" -> "perché").
/// </summary>
internal sealed record Suggestion(string Word, int TypedLength, int Erase = 0);

/// <summary>
/// Cosa fa ogni tasto: applica i modificatori attivi, invia all'applicazione e aggiorna lo stato.
/// Caps vale come Maiuscolo: lettere e accentate maiuscole, Shift nelle combinazioni
/// (Caps + freccia seleziona, Caps + Ctrl + Z = Ctrl+Shift+Z).
/// </summary>
internal sealed class KeyboardController
{
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");
    private readonly WindowsInputInjector injector;
    private readonly VirtualCursor cursor;
    private readonly IWordPredictor predictor;
    private readonly ISpeech speech;
    private readonly Settings settings;

    public KeyboardController(WindowsInputInjector injector, VirtualCursor cursor, KeyboardState state, IWordPredictor predictor,
        PhraseBook phrases, ISpeech speech, Settings settings)
    {
        this.settings = settings;
        this.injector = injector;
        this.cursor = cursor;
        this.predictor = predictor;
        this.speech = speech;
        Phrases = phrases;
        State = state;
        Typing = new TypingBuffer(predictor);
    }

    /// <summary>Ciò che MonKey ha scritto dall'ultimo azzeramento: la base dei suggerimenti.</summary>
    public TypingBuffer Typing { get; }

    /// <summary>Le frasi pronte e le ultime frasi dette.</summary>
    public PhraseBook Phrases { get; }

    // --- Lingua di scrittura ---------------------------------------------------

    /// <summary>
    /// Lingue di scrittura: quelle che hanno un dizionario accanto all'eseguibile (Dictionaries/&lt;lingua&gt;.tsv),
    /// la predefinita per prima e poi le altre in ordine alfabetico.
    /// </summary>
    public static IReadOnlyList<string> Languages { get; } = FindLanguages();

    /// <summary>Lingua di scrittura attuale, come la mostra il tasto della barra (es. "it").</summary>
    public string Language => settings.TypingLanguage;

    /// <summary>Tasto lingua della barra: passa alla lingua successiva, e dopo l'ultima alla prima.</summary>
    public void NextLanguage()
    {
        if (Languages.Count == 0) return;
        int i = Languages.ToList().IndexOf(settings.TypingLanguage);
        settings.TypingLanguage = Languages[(i + 1) % Languages.Count];
    }

    private static IReadOnlyList<string> FindLanguages()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Dictionaries");
        if (!Directory.Exists(folder)) return [Settings.DefaultTypingLanguage];
        var found = Directory.GetFiles(folder, "*.tsv")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n != null && !n.Contains('.'))   // non <lingua>.ngrams, <lingua>.corrections
            .Select(n => n!.ToLowerInvariant())
            .OrderBy(n => n == Settings.DefaultTypingLanguage ? "" : n, StringComparer.Ordinal)
            .ToList();
        return found.Count > 0 ? found : [Settings.DefaultTypingLanguage];
    }

    // --- Suggerimenti -----------------------------------------------------------

    /// <summary>Fino a <paramref name="count"/> suggerimenti per la parola in corso o per la successiva.</summary>
    public IReadOnlyList<Suggestion> Suggestions(int count)
    {
        if (!Typing.CanSuggest) return [];
        var typed = Typing.CurrentWord;
        return predictor.Suggest(Typing.PreviousWords, typed, count)
            .Select(w => ToSuggestion(MatchCase(w, typed), typed))
            .ToList();
    }

    /// <summary>
    /// Di solito il suggerimento continua ciò che è scritto. Se lo corregge ("perche" -> "perché"),
    /// resta la parte in comune e la differenza si cancella all'accettazione. Una maiuscola obbligatoria
    /// (l'inglese "I") conta come differenza: "i" scritto minuscolo si cancella e si riscrive.
    /// </summary>
    private static Suggestion ToSuggestion(string word, string typed)
    {
        int common = 0;
        while (common < typed.Length && common < word.Length
               && char.ToLower(typed[common], Italian) == char.ToLower(word[common], Italian)
               && !(char.IsUpper(word[common]) && char.IsLower(typed[common])))
            common++;
        return new Suggestion(typed[..common] + word[common..], common, typed.Length - common);
    }

    /// <summary>Completa la parola con il suggerimento e aggiunge uno spazio. I modificatori non contano.</summary>
    public void AcceptSuggestion(Suggestion s)
    {
        if (ProtectsPassword) return;   // il campo password è arrivato col dito già sul suggerimento
        for (int i = 0; i < s.Erase; i++)
        {
            OutputBack();
            Typing.Backspace();
        }
        var rest = s.Word[s.TypedLength..] + " ";
        Output(rest);
        Typing.Type(rest);
        State.ConsumeOnce();   // vale come un tasto: Caps "una volta" non resta acceso per la parola dopo
        autoSpace = true;
    }

    // Segni che si attaccano alla parola: se seguono un suggerimento, lo spazio automatico si toglie.
    private const string AttachingPunctuation = ".,;:!?)";

    /// <summary>
    /// Vero subito dopo un suggerimento: l'ultimo carattere inviato è lo spazio aggiunto da MonKey.
    /// Qualsiasi altro tasto lo spegne.
    /// </summary>
    private bool autoSpace;

    /// <summary>Toglie lo spazio automatico se il testo che sta per partire è un segno di punteggiatura.</summary>
    private void RemoveAutoSpaceBefore(string text)
    {
        if (autoSpace && text.Length == 1 && AttachingPunctuation.Contains(text[0]))
        {
            OutputBack();
            Typing.Backspace();
        }
        autoSpace = false;
    }

    /// <summary>Le maiuscole del suggerimento seguono quelle digitate (o Caps, a inizio parola).</summary>
    private string MatchCase(string word, string typed)
    {
        // In inglese il pronome "I" è sempre maiuscolo (anche in "I'm": l'apostrofo divide la parola).
        if (word == "i" && Language == "en") return "I";
        bool allCaps = typed.Length >= 2 ? typed.All(char.IsUpper) : State.Get(Modifier.Caps) == ModifierState.Locked;
        bool firstCap = typed.Length >= 1 ? char.IsUpper(typed[0]) : IsCaps;
        if (allCaps) return word.ToUpper(Italian);
        if (firstCap) return char.ToUpper(word[0], Italian) + word[1..];
        return word;
    }

    /// <summary>
    /// Il cursore di testo potrebbe essersi spostato (clic, cambio di finestra): i suggerimenti ripartono.
    /// In modalità voce il testo sta nella striscia di MonKey, che non si sposta: niente da azzerare.
    /// </summary>
    public void ResetTyping()
    {
        if (State.VoiceMode) return;
        autoSpace = false;
        Typing.Reset();
    }

    // --- Campi password -----------------------------------------------------------

    private bool inPasswordField;

    /// <summary>
    /// Si sta scrivendo in un campo password: niente suggerimenti né apprendimento, e il lucchetto nella barra.
    /// Non in modalità voce, dove il testo va nella striscia di MonKey.
    /// </summary>
    public bool ProtectsPassword => Typing.Suspended;

    public event Action? ProtectsPasswordChanged;

    /// <summary>Il campo col fuoco nell'applicazione è (o non è più) un campo password.</summary>
    public void SetPasswordField(bool on)
    {
        inPasswordField = on;
        UpdatePasswordProtection();
    }

    private void UpdatePasswordProtection()
    {
        bool protect = inPasswordField && !State.VoiceMode;
        if (Typing.Suspended == protect) return;
        autoSpace = false;
        Typing.Suspended = protect;
        ProtectsPasswordChanged?.Invoke();
    }

    /// <summary>Salva le parole apprese (alla chiusura).</summary>
    public void SavePrediction() => predictor.Save();

    /// <summary>Clic del mouse sulla punta del cursore virtuale (tasti della colonna del touchpad).</summary>
    public void MouseClick(bool right) =>
        TouchpadArea.AfterTouch(() =>   // dopo la gestione del tocco, come nel touchpad
        {
            cursor.Apply();
            injector.Click(right);
        });

    public KeyboardState State { get; }

    /// <summary>Vero se è attivo un modificatore che trasforma il tasto in combinazione.</summary>
    private bool IsChord => State.IsActive(Modifier.Ctrl) || State.IsActive(Modifier.Alt) || State.IsActive(Modifier.AltGr);

    private bool IsCaps => State.IsActive(Modifier.Caps);

    /// <summary>Lettera a-z: testo (maiuscolo con Caps) oppure combinazione se c'è Ctrl/Alt/Alt Gr.</summary>
    public void Letter(char lower)
    {
        autoSpace = false;
        if (IsChord)
        {
            SendWithModifiers(Offset(Vk.A, lower - 'a'));   // Ctrl+V, Ctrl+Z, ... cambiano il testo
            Typing.Reset();
        }
        else
        {
            var text = (IsCaps ? char.ToUpperInvariant(lower) : lower).ToString();
            Output(text);
            Typing.Type(text);
        }
        State.ConsumeOnce();
    }

    /// <summary>Simbolo, cifra o emoticon. Le cifre con Ctrl/Alt diventano combinazioni (Ctrl+1, ...).</summary>
    public void Text(string text)
    {
        if (IsChord && text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            autoSpace = false;
            SendWithModifiers(Offset(Vk.D0, text[0] - '0'));
            Typing.Reset();
        }
        else
        {
            RemoveAutoSpaceBefore(text);   // "casa ." diventa "casa."
            var sent = IsCaps ? text.ToUpperInvariant() : text;
            Output(sent);
            Typing.Type(sent);
        }
        State.ConsumeOnce();
    }

    /// <summary>Tasto speciale (Invio, frecce, Tab, ...) con tutti i modificatori attivi.</summary>
    public void Key(Vk vk)
    {
        autoSpace = false;
        bool chord = IsChord;
        if (State.VoiceMode && !chord && vk is Vk.Space or Vk.Back or Vk.Enter)
        {
            VoiceKey(vk);
            return;
        }
        SendWithModifiers(vk);
        State.ConsumeOnce();

        // Il buffer segue solo spazio e cancellazione; tutto il resto può spostare il cursore di testo.
        if (chord) Typing.Reset();
        else if (vk == Vk.Space) Typing.Type(" ");
        else if (vk == Vk.Back) Typing.Backspace();
        else if (vk == Vk.Enter) { Typing.Type("\n"); Typing.Reset(); }   // impara l'ultima parola, poi riparte
        else Typing.Reset();
    }

    /// <summary>F1-F9 dopo Fn: si invia e la pagina torna alle funzioni normali.</summary>
    public void FunctionKey(int number)
    {
        autoSpace = false;
        SendWithModifiers(Offset(Vk.F1, number - 1));
        Typing.Reset();
        State.ConsumeOnce();
        State.SetFnArmed(false);
    }

    /// <summary>
    /// Un tocco attiva il modificatore per il tasto successivo e torna alle lettere;
    /// tocco quando è già attivo = bloccato (torna alle lettere); tocco quando è bloccato = spento.
    /// </summary>
    public void TapModifier(Modifier m)
    {
        if (State.Cycle(m) != ModifierState.Off) State.ShowPage(KeyboardPage.Letters);
    }

    /// <summary>Tocco su ⇄: lettere -> funzioni; da funzioni, simboli o touchpad si torna alle lettere.</summary>
    public void Toggle() =>
        State.ShowPage(State.Page == KeyboardPage.Letters ? KeyboardPage.Functions : KeyboardPage.Letters);

    /// <summary>Pressione prolungata su ⇄: touchpad sulle prime sette colonne.</summary>
    public void ShowTouchpad() => State.ShowPage(KeyboardPage.Touchpad);

    public void OpenEmoji() => State.ShowPage(KeyboardPage.Emoji);

    public void OpenQuickSymbols() => State.ShowPage(KeyboardPage.QuickSymbols);

    public void ShowLetters() => State.ShowPage(KeyboardPage.Letters);

    /// <summary>Simbolo dalla pagina dei simboli rapidi: si scrive e si torna alle lettere.</summary>
    public void QuickSymbol(string symbol)
    {
        Text(symbol);
        ShowLetters();
    }

    // --- Frasi pronte ------------------------------------------------------------

    /// <summary>Pressione prolungata su ␣: la pagina delle frasi al posto della tastiera.</summary>
    public void OpenPhrases() => State.ShowPage(KeyboardPage.Phrases);

    /// <summary>La voce dice la frase (interrompendo quella in corso); la pagina resta aperta.</summary>
    public void SayPhrase(string phrase)
    {
        speech.Speak(phrase);
        Phrases.AddRecent(phrase);
    }

    public void StopSpeech() => speech.Stop();

    public void SelectPhraseGroup(int group) => State.SelectPhraseGroup(group);

    public void NextPhraseGroupPage(int count) => State.NextPhraseGroupPage(count);

    /// <summary>
    /// ✎: modifica delle frasi in una finestra sull'altro schermo (la apre chi ascolta l'evento), sul gruppo
    /// scelto nella pagina frasi. La tastiera torna alle lettere normali: si scrive subito nella finestra.
    /// </summary>
    public void EditPhrases()
    {
        int group = State.PhraseGroup;
        ShowNormalKeyboard();
        PhraseEditorRequested?.Invoke(group);
    }

    /// <summary>Con il gruppo scelto nella pagina frasi.</summary>
    public event Action<int>? PhraseEditorRequested;

    /// <summary>ABC con l'altoparlante: le lettere in modalità voce, con la striscia del testo.</summary>
    public void ShowVoiceKeyboard() => EnterTextMode(voice: true);

    /// <summary>ABC: le lettere normali, che scrivono nell'applicazione. Il testo della striscia resta per la prossima volta.</summary>
    public void ShowNormalKeyboard() => EnterTextMode(voice: false);

    private void EnterTextMode(bool voice)
    {
        autoSpace = false;
        Typing.Reset();   // i suggerimenti ripartono: il testo di prima non è quello su cui si scrive ora
        State.SetVoiceMode(voice);
        UpdatePasswordProtection();
        State.ShowPage(KeyboardPage.Letters);
    }

    // --- Modalità voce: la striscia del testo -------------------------------------

    private string voiceText = "";

    /// <summary>Il testo della striscia, che ↵ fa dire.</summary>
    public string VoiceText
    {
        get => voiceText;
        private set
        {
            voiceText = value;
            VoiceTextChanged?.Invoke();
        }
    }

    public event Action? VoiceTextChanged;

    /// <summary>Testo verso la striscia (modalità voce) o verso l'applicazione.</summary>
    private void Output(string text)
    {
        if (State.VoiceMode) VoiceText += text;
        else injector.SendText(text);
    }

    /// <summary>Cancella l'ultimo carattere (un'emoticon intera) della striscia, o invia ⌫ all'applicazione.</summary>
    private void OutputBack()
    {
        if (!State.VoiceMode) { injector.SendChord(Vk.Back); return; }
        if (voiceText.Length == 0) return;
        var elements = new StringInfo(voiceText);
        VoiceText = elements.SubstringByTextElements(0, elements.LengthInTextElements - 1);
    }

    /// <summary>␣, ⌫ e ↵ in modalità voce. I modificatori "per il prossimo tasto" si consumano come sempre.</summary>
    private void VoiceKey(Vk vk)
    {
        State.ConsumeOnce();
        switch (vk)
        {
            case Vk.Space:
                VoiceText += " ";
                Typing.Type(" ");
                break;
            case Vk.Back:
                OutputBack();
                Typing.Backspace();
                break;
            case Vk.Enter:
                var text = voiceText.Trim();
                Typing.Type("\n");   // impara l'ultima parola, poi riparte
                Typing.Reset();
                VoiceText = "";
                if (text.Length > 0) SayPhrase(text);   // anche fra le ultime frasi dette
                break;
        }
    }

    /// <summary>Tasto 1/2 - 2/2 delle pagine di simboli ed emoticon.
    public void NextSubPage(int count) => State.NextSubPage(count);

    public void ToggleFn() => State.SetFnArmed(!State.FnArmed);

    /// <summary>Codice tasto successivo nella serie (A..Z, 0..9, F1..F12).</summary>
    private static Vk Offset(Vk first, int n) => (Vk)((ushort)first + n);

    private void SendWithModifiers(Vk vk)
    {
        var keys = new List<Vk>();
        if (State.IsActive(Modifier.Ctrl)) keys.Add(Vk.Control);
        if (State.IsActive(Modifier.Alt)) keys.Add(Vk.Alt);
        if (State.IsActive(Modifier.AltGr)) keys.Add(Vk.RMenu);
        if (IsCaps) keys.Add(Vk.Shift);
        keys.Add(vk);
        injector.SendChord(keys.ToArray());
    }
}
