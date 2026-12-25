using System.Globalization;
using MonKey.Spike.Input;
using MonKey.Spike.Prediction;

namespace MonKey.Spike.Keyboard;

/// <summary>Un suggerimento: la parola da mostrare (con le maiuscole giuste) e quante lettere sono già scritte.</summary>
internal sealed record Suggestion(string Word, int TypedLength);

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

    public KeyboardController(WindowsInputInjector injector, VirtualCursor cursor, KeyboardState state, IWordPredictor predictor)
    {
        this.injector = injector;
        this.cursor = cursor;
        this.predictor = predictor;
        State = state;
        Typing = new TypingBuffer(predictor);
    }

    /// <summary>Ciò che MonKey ha scritto dall'ultimo azzeramento: la base dei suggerimenti.</summary>
    public TypingBuffer Typing { get; }

    // --- Suggerimenti -----------------------------------------------------------

    /// <summary>Fino a <paramref name="count"/> suggerimenti per la parola in corso o per la successiva.</summary>
    public IReadOnlyList<Suggestion> Suggestions(int count)
    {
        if (!Typing.CanSuggest) return [];
        var typed = Typing.CurrentWord;
        return predictor.Suggest(Typing.PreviousWords, typed, count)
            .Select(w => new Suggestion(typed + MatchCase(w, typed)[typed.Length..], typed.Length))
            .ToList();
    }

    /// <summary>Completa la parola con il suggerimento e aggiunge uno spazio. I modificatori non contano.</summary>
    public void AcceptSuggestion(Suggestion s)
    {
        var rest = s.Word[s.TypedLength..] + " ";
        injector.SendText(rest);
        Typing.Type(rest);
        State.ConsumeOnce();   // vale come un tasto: Caps "una volta" non resta acceso per la parola dopo
    }

    /// <summary>Le maiuscole del suggerimento seguono quelle digitate (o Caps, a inizio parola).</summary>
    private string MatchCase(string word, string typed)
    {
        bool allCaps = typed.Length >= 2 ? typed.All(char.IsUpper) : State.Get(Modifier.Caps) == ModifierState.Locked;
        bool firstCap = typed.Length >= 1 ? char.IsUpper(typed[0]) : IsCaps;
        if (allCaps) return word.ToUpper(Italian);
        if (firstCap) return char.ToUpper(word[0], Italian) + word[1..];
        return word;
    }

    /// <summary>Il cursore di testo potrebbe essersi spostato (clic, cambio di finestra): i suggerimenti ripartono.</summary>
    public void ResetTyping() => Typing.Reset();

    /// <summary>Salva le parole apprese (alla chiusura).</summary>
    public void SavePrediction() => predictor.Save();

    /// <summary>Clic del mouse sulla punta del cursore virtuale (tasti della colonna del touchpad).</summary>
    public void MouseClick(bool right)
    {
        cursor.Apply();
        injector.Click(right);
    }

    public KeyboardState State { get; }

    /// <summary>Vero se è attivo un modificatore che trasforma il tasto in combinazione.</summary>
    private bool IsChord => State.IsActive(Modifier.Ctrl) || State.IsActive(Modifier.Alt) || State.IsActive(Modifier.AltGr);

    private bool IsCaps => State.IsActive(Modifier.Caps);

    /// <summary>Lettera a-z: testo (maiuscolo con Caps) oppure combinazione se c'è Ctrl/Alt/Alt Gr.</summary>
    public void Letter(char lower)
    {
        if (IsChord)
        {
            SendWithModifiers(Offset(Vk.A, lower - 'a'));   // Ctrl+V, Ctrl+Z, ... cambiano il testo
            Typing.Reset();
        }
        else
        {
            var text = (IsCaps ? char.ToUpperInvariant(lower) : lower).ToString();
            injector.SendText(text);
            Typing.Type(text);
        }
        State.ConsumeOnce();
    }

    /// <summary>Simbolo, cifra o emoticon. Le cifre con Ctrl/Alt diventano combinazioni (Ctrl+1, ...).</summary>
    public void Text(string text)
    {
        if (IsChord && text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            SendWithModifiers(Offset(Vk.D0, text[0] - '0'));
            Typing.Reset();
        }
        else
        {
            var sent = IsCaps ? text.ToUpperInvariant() : text;
            injector.SendText(sent);
            Typing.Type(sent);
        }
        State.ConsumeOnce();
    }

    /// <summary>Tasto speciale (Invio, frecce, Tab, ...) con tutti i modificatori attivi.</summary>
    public void Key(Vk vk)
    {
        bool chord = IsChord;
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

    public void OpenSymbols() => State.ShowPage(KeyboardPage.Symbols);

    public void OpenQuickSymbols() => State.ShowPage(KeyboardPage.QuickSymbols);

    public void ShowLetters() => State.ShowPage(KeyboardPage.Letters);

    /// <summary>Simbolo dalla pagina dei simboli rapidi: si scrive e si torna alle lettere.</summary>
    public void QuickSymbol(string symbol)
    {
        Text(symbol);
        ShowLetters();
    }

    public void NextSymbolSet() => State.NextSymbolSet();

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
