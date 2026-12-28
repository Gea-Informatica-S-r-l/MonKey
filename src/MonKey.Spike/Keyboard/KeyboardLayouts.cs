using MonKey.Spike.Input;

namespace MonKey.Spike.Keyboard;

// Emoji: come Normal, ma disegnato con il carattere a colori delle emoticon.
// Cancel: il ✕ della lente, che annulla il tasto in corso.
internal enum KeyStyle { Normal, Keypad, Toggle, ModifierOnce, ModifierLocked, Suggestion, Emoji, Cancel }

/// <summary>Disegno al posto dell'etichetta: lo traccia la vista.</summary>
internal enum KeyIcon { None, MouseLeft, MouseRight }

/// <summary>
/// Un tasto sulla griglia 8 x 4: posizione, larghezza in colonne, etichetta e azione.
/// <see cref="LongPress"/>, se presente, scatta tenendo premuto il tasto (e il tocco breve non parte).
/// Row = <see cref="KeyboardLayouts.SuggestionRow"/> indica la barra dei suggerimenti sopra i tasti;
/// <see cref="DimLength"/> = quanti caratteri iniziali dell'etichetta disegnare in grigio (la parte già scritta).
/// Con <see cref="Icon"/> il tasto mostra un disegno; l'etichetta resta come descrizione.
/// <see cref="Glyph"/> è un'icona del carattere dei comandi (<see cref="Icons"/>), dopo l'etichetta se c'è.
/// <see cref="HoldGlyph"/>, piccola nell'angolo in alto a destra, dice cosa apre la pressione prolungata.
/// </summary>
internal sealed record KeyDef(int Row, int Column, int Span, string Label, double FontSize, Action Press,
    KeyStyle Style = KeyStyle.Normal, Action? LongPress = null, int DimLength = 0, KeyIcon Icon = KeyIcon.None,
    string? Glyph = null, string? HoldGlyph = null);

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
    private const double PhraseSize = 36;
    private const double IconSize = 52;   // icone dei comandi (✎, ■)
    private const string Backspace = "⌫";
    private const string Enter = "↵";
    private const string Space = "␣";
    private const string Switch = "⇄";

    /// <summary>Riga della barra dei suggerimenti (sopra la fila 0 dei tasti).</summary>
    public const int SuggestionRow = -1;

    /// <summary>Riga della striscia del testo della modalità voce, sopra la barra.</summary>
    public const int VoiceStripRow = -2;
    private const int SuggestionCount = 3;   // larghi due colonne ciascuno, sulle colonne 1-6
    private const double SuggestionSize = 34;

    /// <summary>Colonna della barra in alto con il tasto della lingua (la 7; la 8 è ⚙ e ✕).</summary>
    public const int LanguageColumn = 6;
    private const double LanguageSize = 30;

    /// <summary>
    /// I tasti della barra in alto: i suggerimenti, solo nelle pagine di scrittura (lettere e simboli),
    /// e il tasto della lingua, in tutte. Senza suggerimenti la barra resta vuota, così i tasti non cambiano altezza.
    /// </summary>
    public static IEnumerable<KeyDef> Bar(KeyboardController c)
    {
        // La lingua di scrittura ("IT", "EN"): un tocco passa alla successiva.
        yield return new KeyDef(SuggestionRow, LanguageColumn, 1, c.Language.ToUpperInvariant(), LanguageSize,
            c.NextLanguage, Glyph: Icons.Globe);
        foreach (var s in Suggestions(c)) yield return s;
        // Modalità voce: a destra della striscia del testo, 💬 riporta alle frasi.
        if (ShowsVoiceStrip(c.State))
            yield return new KeyDef(VoiceStripRow, 7, 1, "", SuggestionSize, c.OpenPhrases, KeyStyle.ModifierLocked,
                Glyph: Icons.Message);
    }

    /// <summary>La striscia del testo c'è in modalità voce, tranne nella pagina frasi.</summary>
    public static bool ShowsVoiceStrip(KeyboardState s) => s.VoiceMode && s.Page != KeyboardPage.Phrases;

    /// <summary>
    /// In un campo password il lucchetto sta al posto dei suggerimenti, in tutte le pagine tranne quella delle frasi
    /// (che lì mostra le ultime frasi dette).
    /// </summary>
    public static bool ShowsPasswordLock(KeyboardController c) =>
        c.ProtectsPassword && c.State.Page != KeyboardPage.Phrases;

    private static IEnumerable<KeyDef> Suggestions(KeyboardController c)
    {
        if (c.State.Page == KeyboardPage.Phrases)
        {
            // Nella pagina frasi, al posto dei suggerimenti, le ultime frasi dette: un tocco le ripete.
            int recent = 0;
            foreach (var phrase in c.Phrases.Recent.Take(SuggestionCount))
                yield return new KeyDef(SuggestionRow, recent++ * 2, 2, phrase, SuggestionSize, () => c.SayPhrase(phrase),
                    KeyStyle.Suggestion);
            yield break;
        }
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
        KeyboardPage.Phrases => Phrases(c),
        _ => Letters(c),
    };

    /// <summary>
    /// Il tasto ⇄, uguale in tutte le pagine tranne la larghezza; il mouse nell'angolo dice che tenendolo si apre il
    /// touchpad (non nella pagina touchpad, dove è già aperto).
    /// </summary>
    private static KeyDef SwitchKey(KeyboardController c, int row, int column, int span) =>
        new(row, column, span, Switch, LetterSize, c.Toggle, KeyStyle.Toggle, c.ShowTouchpad,
            HoldGlyph: c.State.Page == KeyboardPage.Touchpad ? null : Icons.Mouse);

    /// <summary>␣: tocco = spazio, pressione prolungata = pagina delle frasi pronte (fumetto nell'angolo). Arancione in modalità voce.</summary>
    private static KeyDef SpaceKey(KeyboardController c, int row, int column, int span) =>
        new(row, column, span, Space, LetterSize, () => c.Key(Vk.Space),
            c.State.VoiceMode ? KeyStyle.ModifierLocked : KeyStyle.Normal, c.OpenPhrases, HoldGlyph: Icons.Message);

    /// <summary>↵; in modalità voce è arancione con l'altoparlante e fa dire il testo della striscia.</summary>
    private static KeyDef EnterKey(KeyboardController c, int row, int column) => c.State.VoiceMode
        ? new(row, column, 1, "", IconSize, () => c.Key(Vk.Enter), KeyStyle.ModifierLocked, Glyph: Icons.Volume)
        : new(row, column, 1, Enter, LetterSize, () => c.Key(Vk.Enter));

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
        yield return SpaceKey(c, 3, 3, 2);
        yield return new KeyDef(3, 5, 1, Backspace, LetterSize, () => c.Key(Vk.Back));
        yield return EnterKey(c, 3, 6);
        yield return SwitchKey(c, 3, 7, 1);
    }

    // --- Simboli: due sottopagine da 26 nei posti di a-z ----------------------------
    // Una fila per tipo, per lingua di scrittura. In italiano le accentate stanno nella 1/2; in inglese al loro posto
    // ci sono i simboli comuni, e le accentate dei prestiti e dei nomi (café, naïve, Müller) vanno nella 2/2.
    // Il tasto 1/2 - 2/2 sta dove nelle lettere c'è Symbol; alle lettere si torna con ⇄.
    // Dopo un simbolo la tastiera torna da sola alle lettere (␣, ⌫ e ↵ invece restano qui).
    private static readonly string[][] ItalianSymbolPages =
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

    private static readonly string[][] EnglishSymbolPages =
    {
        new[]
        {
            ".", ",", "?", "!", ":", ";", "'", "\"",
            "(", ")", "[", "]", "-", "_", "/", "\\",
            "&", "#", "*", "+", "=", "%", "$", "£",
            "@", "€",
        },
        new[]
        {
            "é", "è", "à", "ç", "ö", "ü", "ñ", "°",
            "{", "}", "<", ">", "|", "~", "^", "`",
            "«", "»", "§", "…", "–", "×", "÷", "±",
            "²", "³",
        },
    };

    /// <summary>Le sottopagine dei simboli della lingua di scrittura; per le lingue senza una propria, quelle inglesi.</summary>
    private static string[][] SymbolPagesFor(string language) => language == "it" ? ItalianSymbolPages : EnglishSymbolPages;

    private static IEnumerable<KeyDef> QuickSymbols(KeyboardController c)
    {
        var caps = c.State.IsActive(Modifier.Caps);
        var page = c.State.SubPage;
        var pages = SymbolPagesFor(c.Language);
        var symbols = pages[page];
        for (int i = 0; i < symbols.Length; i++)
        {
            var symbol = symbols[i];
            var label = caps ? symbol.ToUpperInvariant() : symbol;   // con Caps le accentate diventano È, À, ...
            yield return new KeyDef(i / 8, i % 8, 1, label, LetterSize, () => c.QuickSymbol(symbol));
        }
        var count = pages.Length;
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
        yield return SpaceKey(c, 2, 7, 1);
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

    // --- Frasi pronte (pressione prolungata su ␣) -------------------------------------
    //   gruppo 1 | frase      | frase      | ✎
    //   gruppo 2 | frase      | frase      | ■ (ferma la voce)
    //   gruppo 3 | frase      | frase      | ABC + altoparlante (tastiera in modalità voce)
    //   gruppo 4 | frase      | frase      | ABC (tastiera normale, al posto di ⇄)
    // Le frasi sono larghe tre colonne. Oltre 8 frasi l'ultimo posto diventa 1/2; oltre 4 gruppi
    // la colonna 1 ne mostra 3 e la quarta casella cambia blocco. Un tocco su una frase la fa dire.
    private const int PhraseGroupRows = 4;
    private const int PhraseSlots = 8;
    private const int PhraseSpan = 3;

    private static IEnumerable<KeyDef> Phrases(KeyboardController c)
    {
        var groups = c.Phrases.Groups;
        var s = c.State;
        int selected = Math.Min(s.PhraseGroup, groups.Count - 1);

        // Colonna 1: i gruppi.
        int perGroupPage = groups.Count <= PhraseGroupRows ? PhraseGroupRows : PhraseGroupRows - 1;
        int groupPages = Math.Max(1, (groups.Count + perGroupPage - 1) / perGroupPage);
        int groupPage = s.PhraseGroupPage % groupPages;
        for (int row = 0; row < perGroupPage; row++)
        {
            int g = groupPage * perGroupPage + row;
            if (g >= groups.Count) break;
            yield return new KeyDef(row, 0, 1, groups[g].Name, PhraseSize, () => c.SelectPhraseGroup(g),
                g == selected ? KeyStyle.ModifierOnce : KeyStyle.Normal);
        }
        if (groupPages > 1)
            yield return new KeyDef(PhraseGroupRows - 1, 0, 1, $"{groupPage + 1}/{groupPages}", FunctionSize,
                () => c.NextPhraseGroupPage(groupPages));

        // Colonne 2-7: le frasi del gruppo scelto, due per fila.
        if (selected >= 0)
        {
            var phrases = groups[selected].Phrases;
            int perPage = phrases.Count <= PhraseSlots ? PhraseSlots : PhraseSlots - 1;
            int pages = Math.Max(1, (phrases.Count + perPage - 1) / perPage);
            int page = s.SubPage % pages;
            for (int slot = 0; slot < perPage; slot++)
            {
                int i = page * perPage + slot;
                if (i >= phrases.Count) break;
                var phrase = phrases[i];
                yield return new KeyDef(slot / 2, 1 + slot % 2 * PhraseSpan, PhraseSpan, phrase, PhraseSize,
                    () => c.SayPhrase(phrase));
            }
            if (pages > 1)
                yield return new KeyDef(3, 1 + PhraseSpan, PhraseSpan, $"{page + 1}/{pages}", FunctionSize,
                    () => c.NextSubPage(pages));
        }

        // Colonna 8: modifica, ferma la voce, tastiera in modalità voce, tastiera normale.
        yield return new KeyDef(0, 7, 1, "", IconSize, c.EditPhrases, Glyph: Icons.Edit);
        yield return new KeyDef(1, 7, 1, "", IconSize, c.StopSpeech, Glyph: Icons.Stop);
        yield return new KeyDef(2, 7, 1, "ABC", FunctionSize, c.ShowVoiceKeyboard, KeyStyle.ModifierLocked, Glyph: Icons.Volume);
        yield return new KeyDef(3, 7, 1, "ABC", FunctionSize, c.ShowNormalKeyboard, KeyStyle.Toggle);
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
        yield return EnterKey(c, 2, 7);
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
