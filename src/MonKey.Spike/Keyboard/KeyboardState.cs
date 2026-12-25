namespace MonKey.Spike.Keyboard;

// QuickSymbols: i simboli più usati, stesso layout delle lettere (tasto Symbol della pagina lettere).
// Symbols: la pagina a 4 varianti con accentate, simboli rari ed emoticon (tasto Symbol delle funzioni).
internal enum KeyboardPage { Letters, QuickSymbols, Functions, Symbols, Touchpad }

internal enum Modifier { Caps, Ctrl, Alt, AltGr }

/// <summary>Spento, attivo per il prossimo tasto, bloccato finché non si tocca di nuovo.</summary>
internal enum ModifierState { Off, Once, Locked }

/// <summary>
/// Stato della tastiera: pagina visibile, variante dei simboli, modificatori e Fn.
/// Chi disegna i tasti si aggiorna sull'evento <see cref="Changed"/>.
/// </summary>
internal sealed class KeyboardState
{
    public const int SymbolSetCount = 4;   // 1/4, 2/4, 3/4 simboli; 4/4 emoticon

    private readonly Dictionary<Modifier, ModifierState> modifiers =
        Enum.GetValues<Modifier>().ToDictionary(m => m, _ => ModifierState.Off);

    public event Action? Changed;

    public KeyboardPage Page { get; private set; } = KeyboardPage.Letters;

    /// <summary>Variante corrente della pagina Symbol, da 0 a <see cref="SymbolSetCount"/> - 1.</summary>
    public int SymbolSet { get; private set; }

    /// <summary>Vero dopo il tocco su Fn: la pagina funzioni mostra F1-F9.</summary>
    public bool FnArmed { get; private set; }

    public ModifierState Get(Modifier m) => modifiers[m];

    public bool IsActive(Modifier m) => modifiers[m] != ModifierState.Off;

    public void ShowPage(KeyboardPage page)
    {
        Page = page;
        FnArmed = false;
        Changed?.Invoke();
    }

    public void NextSymbolSet()
    {
        SymbolSet = (SymbolSet + 1) % SymbolSetCount;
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

    /// <summary>Testo per la riga di stato, es. "Ctrl (1 tasto), Caps (bloccato)".</summary>
    public string DescribeModifiers()
    {
        var active = modifiers.Where(kv => kv.Value != ModifierState.Off)
            .Select(kv => $"{Label(kv.Key)} ({(kv.Value == ModifierState.Once ? "1 tasto" : "bloccato")})")
            .ToList();
        return active.Count == 0 ? "nessuno" : string.Join(", ", active);
    }

    public static string Label(Modifier m) => m switch
    {
        Modifier.Caps => "Caps",
        Modifier.Ctrl => "Ctrl",
        Modifier.Alt => "Alt",
        Modifier.AltGr => "Alt Gr",
        _ => m.ToString(),
    };
}
