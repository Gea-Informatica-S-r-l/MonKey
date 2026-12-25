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

    // --- Pagina 2: funzioni (32 tasti singoli) --------------------------------
    //   Esc   PrtSc Del    Fn     | 1 2 3 | Symbol
    //   Tab   Win   Alt    Alt Gr | 4 5 6 | ⌫
    //   Caps  Home  ↑      End    | 7 8 9 | ↵
    //   Ctrl  ←     ↓      →      | * 0 # | ⇄
    // Con Fn attivo il tastierino diventa F1-F12 e Home/End diventano PgUp/PgDn;
    // Fn resta evidenziato e un secondo tocco lo spegne.
    private static IEnumerable<KeyDef> Functions(KeyboardController c)
    {
        var s = c.State;
        var fn = s.FnArmed;

        // Colonne 1-4: funzioni disposte come su un PC, frecce a T rovesciata in basso.
        yield return new KeyDef(0, 0, 1, "Esc", FunctionSize, () => c.Key(Vk.Escape));
        yield return new KeyDef(0, 1, 1, "PrtSc", FunctionSize, () => c.Key(Vk.Snapshot));
        yield return new KeyDef(0, 2, 1, "Del", FunctionSize, () => c.Key(Vk.Delete));
        yield return new KeyDef(0, 3, 1, "Fn", FunctionSize, c.ToggleFn,
            fn ? KeyStyle.ModifierOnce : KeyStyle.Normal);

        yield return new KeyDef(1, 0, 1, "Tab", FunctionSize, () => c.Key(Vk.Tab));
        yield return new KeyDef(1, 1, 1, "Win", FunctionSize, () => c.Key(Vk.LWin));
        yield return Mod(c, 1, 2, "Alt", Modifier.Alt);
        yield return Mod(c, 1, 3, "Alt Gr", Modifier.AltGr);

        yield return Mod(c, 2, 0, "Caps", Modifier.Caps);
        yield return fn
            ? new KeyDef(2, 1, 1, "PgUp", FunctionSize, () => c.Key(Vk.PageUp))
            : new KeyDef(2, 1, 1, "Home", FunctionSize, () => c.Key(Vk.Home));
        yield return new KeyDef(2, 2, 1, "↑", LetterSize, () => c.Key(Vk.Up));
        yield return fn
            ? new KeyDef(2, 3, 1, "PgDn", FunctionSize, () => c.Key(Vk.PageDown))
            : new KeyDef(2, 3, 1, "End", FunctionSize, () => c.Key(Vk.End));

        yield return Mod(c, 3, 0, "Ctrl", Modifier.Ctrl);
        yield return new KeyDef(3, 1, 1, "←", LetterSize, () => c.Key(Vk.Left));
        yield return new KeyDef(3, 2, 1, "↓", LetterSize, () => c.Key(Vk.Down));
        yield return new KeyDef(3, 3, 1, "→", LetterSize, () => c.Key(Vk.Right));

        // Colonne 5-7: tastierino come nella pagina Symbol, oppure F1-F12 con Fn.
        for (int i = 0; i < Keypad.Length; i++)
        {
            int row = i / 3, column = 4 + i % 3;
            if (fn)
            {
                int n = i + 1;
                yield return new KeyDef(row, column, 1, $"F{n}", FunctionSize, () => c.FunctionKey(n), KeyStyle.Keypad);
            }
            else
            {
                var digit = Keypad[i];
                yield return new KeyDef(row, column, 1, digit, SymbolSize, () => c.Text(digit), KeyStyle.Keypad);
            }
        }

        // Colonna fissa: Symbol | ⌫ | ↵ | ⇄
        yield return new KeyDef(0, 7, 1, "Symbol", FunctionSize, c.OpenSymbols);
        yield return new KeyDef(1, 7, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return new KeyDef(2, 7, 1, Enter, LetterSize, () => c.Key(Vk.Enter));
        yield return SwitchKey(c, 3, 7, 1);
    }

    private static KeyDef Mod(KeyboardController c, int row, int column, string label, Modifier m) =>
        new(row, column, 1, label, FunctionSize, () => c.TapModifier(m), ModStyle(c.State, m));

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
