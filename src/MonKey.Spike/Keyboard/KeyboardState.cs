namespace MonKey.Spike.Keyboard;

// QuickSymbols: simboli e accentate in due sottopagine, stesso layout delle lettere (tasto Symbol delle lettere).
// Emoji: emoticon a colori in due sottopagine (tasto 😀 della pagina funzioni).
// Phrases: frasi pronte da far dire alla voce (pressione prolungata su ␣).
internal enum KeyboardPage { Letters, QuickSymbols, Functions, Emoji, Touchpad, Phrases }

internal enum Modifier { Caps, Ctrl, Alt, AltGr }

/// <summary>Spento, attivo per il prossimo tasto, bloccato finché non si tocca di nuovo.</summary>
internal enum ModifierState { Off, Once, Locked }

/// <summary>
/// Stato della tastiera: pagina visibile, variante dei simboli, modificatori e Fn.
/// Chi disegna i tasti si aggiorna sull'evento <see cref="Changed"/>.
/// </summary>
internal sealed class KeyboardState
{
    private readonly Dictionary<Modifier, ModifierState> modifiers =
        Enum.GetValues<Modifier>().ToDictionary(m => m, _ => ModifierState.Off);

    public event Action? Changed;

    public KeyboardPage Page { get; private set; } = KeyboardPage.Letters;

    /// <summary>Sottopagina di simboli, emoticon o frasi (0 = 1/2, 1 = 2/2...). Ogni cambio di pagina riparte da 0.</summary>
    public int SubPage { get; private set; }

    /// <summary>
    /// Modalità voce (ABC con l'altoparlante nella pagina frasi): testo, ␣ e ⌫ vanno alla striscia sopra la barra
    /// invece che all'applicazione, e ↵ la fa dire. Resta accesa cambiando pagina; la spegne ABC della pagina frasi.
    /// </summary>
    public bool VoiceMode { get; private set; }

    public void SetVoiceMode(bool on)
    {
        if (VoiceMode == on) return;
        VoiceMode = on;
        Changed?.Invoke();
    }

    /// <summary>Gruppo di frasi scelto nella pagina frasi; resta scelto quando si torna alla pagina.</summary>
    public int PhraseGroup { get; private set; }

    /// <summary>Quale blocco di gruppi mostra la colonna 1, se i gruppi sono più di quanti ne stanno.</summary>
    public int PhraseGroupPage { get; private set; }

    /// <summary>Vero dopo il tocco su Fn: la pagina funzioni mostra F1-F12.</summary>
    public bool FnArmed { get; private set; }

    /// <summary>Ingrandimenti della lente, scelti in ordine toccando il tasto; dopo l'ultimo la lente si spegne.</summary>
    public static readonly double[] LensLevels = [1.5, 2.0, 2.5];

    /// <summary>0 = lente spenta, poi 1..<see cref="LensLevels"/>.Length.</summary>
    public int LensLevel { get; private set; }

    /// <summary>Modalità lente: tenendo fermo il dito, la tastiera si ingrandisce attorno a esso.</summary>
    public bool LensMode => LensLevel > 0;

    /// <summary>Quanto ingrandisce la lente al livello attuale (1 se spenta).</summary>
    public double LensZoom => LensMode ? LensLevels[LensLevel - 1] : 1;

    /// <summary>Spenta -> 1,5x -> 2x -> 2,5x -> spenta.</summary>
    public void NextLensLevel()
    {
        LensLevel = (LensLevel + 1) % (LensLevels.Length + 1);
        Changed?.Invoke();
    }

    public ModifierState Get(Modifier m) => modifiers[m];

    public bool IsActive(Modifier m) => modifiers[m] != ModifierState.Off;

    public void ShowPage(KeyboardPage page)
    {
        Page = page;
        SubPage = 0;
        FnArmed = false;
        Changed?.Invoke();
    }

    /// <summary>Passa alla sottopagina successiva (1/2 -> 2/2 -> 1/2).</summary>
    public void NextSubPage(int count)
    {
        SubPage = (SubPage + 1) % count;
        Changed?.Invoke();
    }

    /// <summary>Sceglie un gruppo di frasi e riparte dalla sua prima sottopagina.</summary>
    public void SelectPhraseGroup(int group)
    {
        PhraseGroup = group;
        SubPage = 0;
        Changed?.Invoke();
    }

    /// <summary>Passa al blocco successivo di gruppi nella colonna 1.</summary>
    public void NextPhraseGroupPage(int count)
    {
        PhraseGroupPage = (PhraseGroupPage + 1) % count;
        Changed?.Invoke();
    }

    public void SetFnArmed(bool armed)
    {
        FnArmed = armed;
        Changed?.Invoke();
    }

    /// <summary>Spento -> per il prossimo tasto -> bloccato -> spento. Restituisce il nuovo stato.</summary>
    public ModifierState Cycle(Modifier m)
    {
        modifiers[m] = modifiers[m] switch
        {
            ModifierState.Off => ModifierState.Once,
            ModifierState.Once => ModifierState.Locked,
            _ => ModifierState.Off,
        };
        Changed?.Invoke();
        return modifiers[m];
    }

    /// <summary>Dopo un tasto normale si spengono i modificatori "per il prossimo tasto"; i bloccati restano.</summary>
    public void ConsumeOnce()
    {
        var changed = false;
        foreach (var m in modifiers.Keys.ToList())
            if (modifiers[m] == ModifierState.Once) { modifiers[m] = ModifierState.Off; changed = true; }
        if (changed) Changed?.Invoke();
    }
}
