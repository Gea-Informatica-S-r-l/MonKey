using MonKey.Spike.Input;

namespace MonKey.Spike.Keyboard;

internal enum KeyStyle { Normal, Keypad, Toggle, ModifierOnce, ModifierLocked }

/// <summary>
/// Un tasto sulla griglia 8 x 4: posizione, larghezza in colonne, etichetta e azione.
/// <see cref="LongPress"/>, se presente, scatta tenendo premuto il tasto (e il tocco breve non parte).
/// </summary>
internal sealed record KeyDef(int Row, int Column, int Span, string Label, double FontSize, Action Press,
    KeyStyle Style = KeyStyle.Normal, Action? LongPress = null);

/// <summary>
/// Le pagine della tastiera, descritte come elenco di tasti. Griglia di 8 colonne x 4 file;
/// il tasto ⇄ sta sempre in fondo a destra: tocco = pagina successiva, pressione prolungata = touchpad.
/// Le etichette dei tasti usano la terminologia inglese (Del, PrtSc, ...).
/// </summary>
internal static class KeyboardLayouts
{
    private const double LetterSize = 72;
    private const double FunctionSize = 40;
    private const double SymbolSize = 64;
    private const double EmojiSize = 56;
    private const double ClickLabelSize = 32;
    private const string Backspace = "⌫";
    private const string Enter = "↵";
    private const string Space = "␣";
    private const string Switch = "⇄";

    public static IEnumerable<KeyDef> For(KeyboardController c) => c.State.Page switch
    {
        KeyboardPage.Functions => Functions(c),
        KeyboardPage.Symbols => Symbols(c),
        KeyboardPage.Touchpad => TouchpadColumn(c),
        _ => Letters(c),
    };

    /// <summary>Il tasto ⇄, uguale in tutte le pagine tranne la larghezza.</summary>
    private static KeyDef SwitchKey(KeyboardController c, int row, int column, int span) =>
        new(row, column, span, Switch, LetterSize, c.Toggle, KeyStyle.Toggle, c.ShowTouchpad);

    // --- Pagina 1: lettere ----------------------------------------------------
    private static IEnumerable<KeyDef> Letters(KeyboardController c)
    {
        var caps = c.State.IsActive(Modifier.Caps);
        for (int i = 0; i < 26; i++)
        {
            var lower = (char)('a' + i);
            var label = (caps ? char.ToUpperInvariant(lower) : lower).ToString();
            yield return new KeyDef(i / 8, i % 8, 1, label, LetterSize, () => c.Letter(lower));
        }
        // Ultima fila: Y Z | Del | ␣ (2) | ⌫ | ↵ | ⇄
        yield return new KeyDef(3, 2, 1, "Del", FunctionSize, () => c.Key(Vk.Delete));
        yield return new KeyDef(3, 3, 2, Space, LetterSize, () => c.Key(Vk.Space));
        yield return new KeyDef(3, 5, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return new KeyDef(3, 6, 1, Enter, LetterSize, () => c.Key(Vk.Enter));
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Touchpad: occupa le colonne 1-7 (lo mette la vista); qui solo l'ultima colonna --
    // Clic destro, clic sinistro, un posto libero che li separa da ⇄, poi ⇄.
    private static IEnumerable<KeyDef> TouchpadColumn(KeyboardController c)
    {
        yield return new KeyDef(0, 7, 1, "Right click", ClickLabelSize, () => c.MouseClick(right: true));
        yield return new KeyDef(1, 7, 1, "Left click", ClickLabelSize, () => c.MouseClick(right: false));
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Pagina 2: funzioni (tasti doppi, 4 per fila) -------------------------
    private static IEnumerable<KeyDef> Functions(KeyboardController c)
    {
        var s = c.State;

        // Prime 9 posizioni (file 1-2 e inizio della 3): le funzioni, oppure F1-F9 dopo Fn.
        IEnumerable<(string Label, Action Press, KeyStyle Style)> firstNine = s.FnArmed
            ? Enumerable.Range(1, 9).Select(n => ($"F{n}", (Action)(() => c.FunctionKey(n)), KeyStyle.Normal))
            : new (string, Action, KeyStyle)[]
            {
                ("Caps", () => c.TapModifier(Modifier.Caps), ModStyle(s, Modifier.Caps)),
                ("Tab", () => c.Key(Vk.Tab), KeyStyle.Normal),
                ("Symbol", c.OpenSymbols, KeyStyle.Normal),
                ("Ctrl", () => c.TapModifier(Modifier.Ctrl), ModStyle(s, Modifier.Ctrl)),
                ("Alt", () => c.TapModifier(Modifier.Alt), ModStyle(s, Modifier.Alt)),
                ("Alt Gr", () => c.TapModifier(Modifier.AltGr), ModStyle(s, Modifier.AltGr)),
                ("Fn", c.ToggleFn, KeyStyle.Normal),
                ("Del", () => c.Key(Vk.Delete), KeyStyle.Normal),
                ("PrtSc", () => c.Key(Vk.Snapshot), KeyStyle.Normal),
            };

        int slot = 0;
        foreach (var (label, press, style) in firstNine)
        {
            yield return new KeyDef(slot / 4, slot % 4 * 2, 2, label, FunctionSize, press, style);
            slot++;
        }

        // Fila 3: [PrtSc/F9] ↑ Esc Win ; fila 4: ← ↓ → ⇄  (frecce a T rovesciata)
        yield return new KeyDef(2, 2, 2, "↑", LetterSize, () => c.Key(Vk.Up));
        yield return new KeyDef(2, 4, 2, s.FnArmed ? "Exit Fn" : "Esc", FunctionSize,
            s.FnArmed ? c.ToggleFn : () => c.Key(Vk.Escape));
        yield return new KeyDef(2, 6, 2, "Win", FunctionSize, () => c.Key(Vk.LWin));
        yield return new KeyDef(3, 0, 2, "←", LetterSize, () => c.Key(Vk.Left));
        yield return new KeyDef(3, 2, 2, "↓", LetterSize, () => c.Key(Vk.Down));
        yield return new KeyDef(3, 4, 2, "→", LetterSize, () => c.Key(Vk.Right));
        yield return SwitchKey(c, 3, 6, 2);
    }

    private static KeyStyle ModStyle(KeyboardState s, Modifier m) => s.Get(m) switch
    {
        ModifierState.Once => KeyStyle.ModifierOnce,
        ModifierState.Locked => KeyStyle.ModifierLocked,
        _ => KeyStyle.Normal,
    };

    // --- Pagina 3: Symbol (4 varianti) ------------------------------------------
    // Varianti 1-3: 16 simboli a sinistra (colonne 1-4), tastierino fisso (5-7).
    // Variante 4: 28 emoticon sulle colonne 1-7, senza tastierino. "" = posto libero.
    private static readonly string[][] SymbolSets =
    {
        new[] { ".", ",", "?", "!", "'", "\"", ":", ";", "è", "é", "à", "ò", "ù", "ì", "@", "€" },
        new[] { "-", "_", "/", "\\", "(", ")", "[", "]", "+", "=", "%", "&", "<", ">", "{", "}" },
        new[] { "$", "£", "°", "§", "|", "~", "^", "`", "ç", "", "", "", "", "", "", "" },
    };

    private static readonly string[] Emoji =
    {
        "😀", "😂", "😊", "😍", "😘", "😉", "😎",
        "🤔", "😅", "😢", "😭", "😡", "😮", "🙏",
        "👍", "👎", "👏", "👌", "✌️", "💪", "👋",
        "❤️", "🔥", "🎉", "✅", "❌", "⭐", "☀️",
    };

    private static readonly string[] Keypad = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };

    private static IEnumerable<KeyDef> Symbols(KeyboardController c)
    {
        var set = c.State.SymbolSet;
        if (set < SymbolSets.Length)
        {
            var symbols = SymbolSets[set];
            for (int i = 0; i < symbols.Length; i++)
            {
                var symbol = symbols[i];
                if (symbol.Length == 0) continue;   // posto libero
                yield return new KeyDef(i / 4, i % 4, 1, symbol, SymbolSize, () => c.Text(symbol));
            }
            for (int i = 0; i < Keypad.Length; i++)
            {
                var digit = Keypad[i];
                yield return new KeyDef(i / 3, 4 + i % 3, 1, digit, SymbolSize, () => c.Text(digit), KeyStyle.Keypad);
            }
        }
        else
        {
            for (int i = 0; i < Emoji.Length; i++)
            {
                var emoji = Emoji[i];
                yield return new KeyDef(i / 7, i % 7, 1, emoji, EmojiSize, () => c.Text(emoji));
            }
        }

        // Colonna fissa: variante | ⌫ | ␣ | ⇄
        yield return new KeyDef(0, 7, 1, $"{set + 1}/{KeyboardState.SymbolSetCount}", 36, c.NextSymbolSet);
        yield return new KeyDef(1, 7, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return new KeyDef(2, 7, 1, Space, LetterSize, () => c.Key(Vk.Space));
        yield return SwitchKey(c, 3, 7, 1);
    }
}
