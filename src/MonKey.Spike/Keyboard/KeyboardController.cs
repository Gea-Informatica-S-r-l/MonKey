using MonKey.Spike.Input;

namespace MonKey.Spike.Keyboard;

/// <summary>
/// Cosa fa ogni tasto: applica i modificatori attivi, invia all'applicazione e aggiorna lo stato.
/// Caps vale come Maiuscolo: lettere e accentate maiuscole, Shift nelle combinazioni
/// (Caps + freccia seleziona, Caps + Ctrl + Z = Ctrl+Shift+Z).
/// </summary>
internal sealed class KeyboardController
{
    private readonly WindowsInputInjector injector;
    private readonly VirtualCursor cursor;

    public KeyboardController(WindowsInputInjector injector, VirtualCursor cursor, KeyboardState state)
    {
        this.injector = injector;
        this.cursor = cursor;
        State = state;
    }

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
        if (IsChord) SendWithModifiers(Offset(Vk.A, lower - 'a'));
        else injector.SendText((IsCaps ? char.ToUpperInvariant(lower) : lower).ToString());
        State.ConsumeOnce();
    }

    /// <summary>Simbolo, cifra o emoticon. Le cifre con Ctrl/Alt diventano combinazioni (Ctrl+1, ...).</summary>
    public void Text(string text)
    {
        if (IsChord && text.Length == 1 && char.IsAsciiDigit(text[0]))
            SendWithModifiers(Offset(Vk.D0, text[0] - '0'));
        else
            injector.SendText(IsCaps ? text.ToUpperInvariant() : text);
        State.ConsumeOnce();
    }

    /// <summary>Tasto speciale (Invio, frecce, Tab, ...) con tutti i modificatori attivi.</summary>
    public void Key(Vk vk)
    {
        SendWithModifiers(vk);
        State.ConsumeOnce();
    }

    /// <summary>F1-F9 dopo Fn: si invia e la pagina torna alle funzioni normali.</summary>
    public void FunctionKey(int number)
    {
        SendWithModifiers(Offset(Vk.F1, number - 1));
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
