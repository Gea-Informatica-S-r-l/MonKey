using MonKey.Spike.Input;

namespace MonKey.Spike.Keyboard;

// Emoji: come Normal, ma disegnato con il carattere a colori delle emoticon.
// Cancel: il ✕ della lente, che annulla il tasto in corso.
internal enum KeyStyle { Normal, Keypad, Toggle, ModifierOnce, ModifierLocked, Suggestion, Emoji, Cancel }

/// <summary>Disegno al posto dell'etichetta: lo traccia la vista.</summary>
internal enum KeyIcon { None, MouseLeft, MouseRight, Lens }

/// <summary>
/// Un tasto sulla griglia 8 x 4: posizione, larghezza in colonne, etichetta e azione.
/// <see cref="LongPress"/>, se presente, scatta tenendo premuto il tasto (e il tocco breve non parte).
/// Row = <see cref="KeyboardLayouts.SuggestionRow"/> indica la barra dei suggerimenti sopra i tasti;
/// <see cref="DimLength"/> = quanti caratteri iniziali dell'etichetta disegnare in grigio (la parte già scritta).
/// Con <see cref="Icon"/> il tasto mostra un disegno; l'etichetta resta come descrizione.
/// </summary>
internal sealed record KeyDef(int Row, int Column, int Span, string Label, double FontSize, Action Press,
    KeyStyle Style = KeyStyle.Normal, Action? LongPress = null, int DimLength = 0, KeyIcon Icon = KeyIcon.None);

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

    /// <summary>Riga della barra dei suggerimenti (sopra la fila 0 dei tasti).</summary>
    public const int SuggestionRow = -1;
    private const int SuggestionCount = 3;   // larghi due colonne ciascuno, sulle colonne 1-6
    private const double SuggestionSize = 34;

    /// <summary>Colonna della barra in alto con il tasto della lente (la 7; la 8 è diagnostica e Chiudi).</summary>
    public const int LensColumn = 6;
    private static readonly System.Globalization.CultureInfo Italian = System.Globalization.CultureInfo.GetCultureInfo("it-IT");

    /// <summary>
    /// I tasti della barra in alto: i suggerimenti, solo nelle pagine di scrittura (lettere e simboli),
    /// e il tasto della lente, in tutte. Senza suggerimenti la barra resta vuota, così i tasti non cambiano altezza.
    /// </summary>
    public static IEnumerable<KeyDef> Bar(KeyboardController c)
    {
        // Spenta: il disegno della lente. Accesa: arancione, con l'ingrandimento scelto ("2×").
        var state = c.State;
        yield return state.LensMode
            ? new KeyDef(SuggestionRow, LensColumn, 1, state.LensZoom.ToString("0.#", Italian) + "×", SuggestionSize,
                c.NextLensLevel, KeyStyle.ModifierLocked)
            : new KeyDef(SuggestionRow, LensColumn, 1, "Zoom", FunctionSize, c.NextLensLevel, Icon: KeyIcon.Lens);
        foreach (var s in Suggestions(c)) yield return s;
    }

    private static IEnumerable<KeyDef> Suggestions(KeyboardController c)
    {
        if (c.State.Page is not (KeyboardPage.Letters or KeyboardPage.QuickSymbols)) yield break;
        int slot = 0;
        foreach (var s in c.Suggestions(SuggestionCount))
        {
            yield return new KeyDef(SuggestionRow, slot * 2, 2, s.Word, SuggestionSize, () => c.AcceptSuggestion(s),
                KeyStyle.Suggestion, DimLength: s.TypedLength);
            slot++;
        }
    }

    public static IEnumerable<KeyDef> For(KeyboardController c) => c.State.Page switch
    {
        KeyboardPage.QuickSymbols => QuickSymbols(c),
        KeyboardPage.Functions => Functions(c),
        KeyboardPage.Emoji => Emoji(c),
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
        // Ultima fila: Y Z | Symbol | ␣ (2) | ⌫ | ↵ | ⇄
        foreach (var key in BottomRow(c, "Symbol", c.OpenQuickSymbols)) yield return key;
    }

    /// <summary>
    /// Ultima fila comune a lettere e simboli: dopo le prime due posizioni,
    /// il tasto di pagina (Symbol / 1/2 / 2/2), ␣ doppio, ⌫, ↵, ⇄.
    /// </summary>
    private static IEnumerable<KeyDef> BottomRow(KeyboardController c, string pageLabel, Action openPage)
    {
        yield return new KeyDef(3, 2, 1, pageLabel, FunctionSize, openPage);
        yield return new KeyDef(3, 3, 2, Space, LetterSize, () => c.Key(Vk.Space));
        yield return new KeyDef(3, 5, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return new KeyDef(3, 6, 1, Enter, LetterSize, () => c.Key(Vk.Enter));
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Simboli: due sottopagine da 26 nei posti di a-z ----------------------------
    // Una fila per tipo. Nella 1/2 le accentate, per chi scrive in italiano.
    // Il tasto 1/2 - 2/2 sta dove nelle lettere c'è Symbol; alle lettere si torna con ⇄.
    // Dopo un simbolo la tastiera torna da sola alle lettere (␣, ⌫ e ↵ invece restano qui).
    private static readonly string[][] QuickSymbolPages =
    {
        new[]
        {
            ".", ",", "?", "!", ":", ";", "'", "\"",
            "(", ")", "[", "]", "-", "_", "/", "\\",
            "è", "é", "à", "ò", "ù", "ì", "ç", "°",
            "@", "€",
        },
        new[]
        {
            "+", "=", "*", "%", "<", ">", "&", "#",
            "{", "}", "$", "£", "|", "~", "^", "`",
            "«", "»", "§", "…", "–", "×", "÷", "±",
            "²", "³",
        },
    };

    private static IEnumerable<KeyDef> QuickSymbols(KeyboardController c)
    {
        var caps = c.State.IsActive(Modifier.Caps);
        var page = c.State.SubPage;
        var symbols = QuickSymbolPages[page];
        for (int i = 0; i < symbols.Length; i++)
        {
            var symbol = symbols[i];
            var label = caps ? symbol.ToUpperInvariant() : symbol;   // con Caps le accentate diventano È, À, ...
            yield return new KeyDef(i / 8, i % 8, 1, label, LetterSize, () => c.QuickSymbol(symbol));
        }
        var count = QuickSymbolPages.Length;
        foreach (var key in BottomRow(c, $"{page + 1}/{count}", () => c.NextSubPage(count))) yield return key;
    }

    // --- Emoticon: due sottopagine da 28 sulle colonne 1-7 --------------------------
    // Colonna fissa: 1/2 - 2/2, ⌫, ␣, ⇄. Dopo un'emoticon la pagina resta aperta (spesso se ne mettono più di una).
    private static readonly string[][] EmojiPages =
    {
        new[]
        {
            "😀", "😂", "😊", "😍", "😘", "😉", "😎",
            "🤔", "😅", "😢", "😭", "😡", "😮", "🙏",
            "👍", "👎", "👏", "👌", "✌️", "💪", "👋",
            "❤️", "🔥", "🎉", "✅", "❌", "⭐", "☀️",
        },
        new[]
        {
            "🥰", "😴", "🤗", "😇", "🙄", "😬", "🤒",
            "😱", "🥳", "😋", "🤣", "😔", "😏", "🤞",
            "🙌", "🤝", "💯", "💙", "💔", "🌹", "🎂",
            "☕", "🍕", "🏠", "🚗", "📞", "💊", "🐶",
        },
    };

    private static IEnumerable<KeyDef> Emoji(KeyboardController c)
    {
        var page = c.State.SubPage;
        var emoji = EmojiPages[page];
        for (int i = 0; i < emoji.Length; i++)
        {
            var e = emoji[i];
            yield return new KeyDef(i / 7, i % 7, 1, e, EmojiSize, () => c.Text(e), KeyStyle.Emoji);
        }
        var count = EmojiPages.Length;
        yield return new KeyDef(0, 7, 1, $"{page + 1}/{count}", FunctionSize, () => c.NextSubPage(count));
        yield return new KeyDef(1, 7, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return new KeyDef(2, 7, 1, Space, LetterSize, () => c.Key(Vk.Space));
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Touchpad: occupa le colonne 1-7 (lo mette la vista); qui solo l'ultima colonna --
    // Clic destro, clic sinistro, un posto libero che li separa da ⇄, poi ⇄.
    private static IEnumerable<KeyDef> TouchpadColumn(KeyboardController c)
    {
        yield return new KeyDef(0, 7, 1, "Right click", ClickLabelSize, () => c.MouseClick(right: true), Icon: KeyIcon.MouseRight);
        yield return new KeyDef(1, 7, 1, "Left click", ClickLabelSize, () => c.MouseClick(right: false), Icon: KeyIcon.MouseLeft);
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Pagina 2: funzioni (32 tasti singoli) --------------------------------
    //   Esc   PrtSc Del    Fn     | 1 2 3 | 😀 (emoticon)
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

        // Colonna fissa: emoticon | ⌫ | ↵ | ⇄
        yield return new KeyDef(0, 7, 1, "😀", EmojiSize, c.OpenEmoji, KeyStyle.Emoji);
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

    // Tastierino telefonico della pagina funzioni (colonne 5-7).
    private static readonly string[] Keypad = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };
}
