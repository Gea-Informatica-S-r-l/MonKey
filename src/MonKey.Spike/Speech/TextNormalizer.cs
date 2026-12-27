using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MonKey.Spike.Speech;

/// <summary>
/// Prepara il testo per espeak-ng, che legge male alcune forme scritte: "dott." chiude la frase,
/// "1°" diventa "uno gradi", "8:05" "otto e zero cinque", "mg" "emme gi", le emoticon "faccina con un gran sorriso".
/// Solo per l'italiano; le altre lingue passano così come sono.
/// </summary>
/// <remarks>
/// Le regole valgono per frasi brevi scritte a mano (frasi pronte, striscia della modalità voce), non per testi qualsiasi:
/// quando una forma è ambigua si sceglie la lettura più probabile in quel contesto.
/// </remarks>
internal static partial class TextNormalizer
{
    /// <summary>Numeri senza separatori da almeno tante cifre si leggono cifra per cifra (telefono, codici).</summary>
    private const string DigitByDigitLength = "6";

    // Abbreviazioni: forma scritta → lettura. I titoli precedono un nome e non chiudono mai la frase;
    // le altre, se dopo viene una maiuscola o il testo finisce, si tengono il punto.
    private static readonly (string Written, string Spoken, bool Title)[] Abbreviations =
    [
        ("dott.ssa", "dottoressa", true), ("dott.", "dottor", true), ("dr.ssa", "dottoressa", true), ("dr.", "dottor", true),
        ("sig.ra", "signora", true), ("sig.na", "signorina", true), ("sig.ri", "signori", true), ("sig.", "signor", true),
        ("prof.ssa", "professoressa", true), ("prof.", "professor", true),
        ("avv.", "avvocato", true), ("ing.", "ingegner", true), ("arch.", "architetto", true),
        ("geom.", "geometra", true), ("rag.", "ragionier", true), ("egr.", "egregio", true),
        ("gent.mo", "gentilissimo", true), ("gent.ma", "gentilissima", true), ("gent.mi", "gentilissimi", true),
        ("c.so", "corso", true), ("v.le", "viale", true), ("p.zza", "piazza", true), ("p.za", "piazza", true),
        ("ecc.", "eccetera", false), ("ad es.", "ad esempio", false), ("es.", "per esempio", false),
        ("pagg.", "pagine", false), ("pag.", "pagina", false), ("cap.", "capitolo", false),
        ("tel.", "telefono", false), ("cell.", "cellulare", false), ("ca.", "circa", false),
    ];

    // Unità di misura dopo un numero: singolare (con 1) e plurale.
    private static readonly Dictionary<string, (string One, string Many)> Units = new(StringComparer.Ordinal)
    {
        ["mg"] = ("milligrammo", "milligrammi"), ["g"] = ("grammo", "grammi"), ["kg"] = ("chilo", "chili"),
        ["ml"] = ("millilitro", "millilitri"), ["cl"] = ("centilitro", "centilitri"), ["l"] = ("litro", "litri"),
        ["mm"] = ("millimetro", "millimetri"), ["cm"] = ("centimetro", "centimetri"), ["m"] = ("metro", "metri"),
        ["km"] = ("chilometro", "chilometri"), ["h"] = ("ora", "ore"), ["min"] = ("minuto", "minuti"),
    };

    private static readonly string[] Months =
        ["gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre"];

    // Parole dopo cui "N°" è un ordinale ("il 1° maggio", "al 2° piano"); altrove sono gradi ("ci sono 5°").
    private static readonly HashSet<string> OrdinalLeads = new(StringComparer.OrdinalIgnoreCase)
    {
        "il", "lo", "la", "i", "gli", "le", "l", "un", "uno", "una",
        "al", "allo", "alla", "del", "dello", "della", "dal", "dallo", "dalla",
        "nel", "nello", "nella", "sul", "sullo", "sulla", "col", "per", "ogni",
    };

    private static readonly Regex AbbreviationPattern = BuildAbbreviationPattern();

    public static string Normalize(string language, string text)
    {
        // Emoticon e faccine in ogni lingua; il resto (abbreviazioni, date, euro, unità, ...) solo in italiano.
        text = RemoveEmoji(text);
        text = AsciiSmiley().Replace(text, " ");
        if (!language.StartsWith("it", StringComparison.OrdinalIgnoreCase)) return MultipleSpaces().Replace(text, " ").Trim();
        text = AbbreviationPattern.Replace(text, ExpandAbbreviation);
        text = NumberSign().Replace(text, "numero ");
        text = Date().Replace(text, ExpandDate);
        text = Time().Replace(text, ExpandTime);
        text = EuroBefore().Replace(text, m => Money(m.Groups["n"].Value, m.Groups["c"].Value));
        text = EuroAfter().Replace(text, m => Money(m.Groups["n"].Value, m.Groups["c"].Value));
        text = Celsius().Replace(text, m => Degrees(m.Groups["n"].Value));
        text = DegreeOrOrdinal().Replace(text, ExpandDegreeOrOrdinal);
        text = Unit().Replace(text, ExpandUnit);
        text = LongNumber().Replace(text, m => string.Join(' ', m.Value.ToCharArray()));
        return MultipleSpaces().Replace(text, " ").Trim();
    }

    /// <summary>Toglie emoticon, modificatori della pelle, selettori di variante e unioni (ZWJ): la voce non le legge.</summary>
    private static string RemoveEmoji(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            int v = rune.Value;
            bool emoji = v is >= 0x1F000 and <= 0x1FAFF or >= 0x2600 and <= 0x27BF or >= 0x2B00 and <= 0x2BFF
                or 0xFE0F or 0xFE0E or 0x200D or 0x20E3 or >= 0xE0020 and <= 0xE007F;
            sb.Append(emoji ? " " : rune.ToString());
        }
        return sb.ToString();
    }

    private static Regex BuildAbbreviationPattern()
    {
        var alternatives = Abbreviations
            .OrderByDescending(a => a.Written.Length)
            .Select(a => Regex.Escape(a.Written).Replace(@"\ ", @"\s+") + (char.IsLetter(a.Written[^1]) ? @"(?!\p{L})" : ""));
        return new Regex(@"(?<![\p{L}.])(?<a>" + string.Join("|", alternatives) + ")",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string ExpandAbbreviation(Match m)
    {
        var written = MultipleSpaces().Replace(m.Groups["a"].Value, " ");
        var (_, spoken, title) = Abbreviations.First(a => a.Written.Equals(written, StringComparison.OrdinalIgnoreCase));
        if (title || !written.EndsWith('.')) return spoken;
        // Il punto dell'abbreviazione vale anche come fine frase se dopo c'è una maiuscola o niente.
        var rest = m.Result("$'").TrimStart();
        return rest.Length == 0 || char.IsUpper(rest[0]) ? spoken + "." : spoken;
    }

    private static string ExpandDate(Match m)
    {
        int day = int.Parse(m.Groups["d"].Value), month = int.Parse(m.Groups["m"].Value);
        if (day is < 1 or > 31 || month is < 1 or > 12) return m.Value;
        var year = m.Groups["y"].Value;
        if (year.Length == 2) year = "20" + year;
        return $"{(day == 1 ? "1º" : day.ToString(CultureInfo.InvariantCulture))} {Months[month - 1]} {year}";
    }

    /// <summary>"8:05" → "8 e 5", "14.00" → "14".</summary>
    private static string ExpandTime(Match m)
    {
        int minutes = int.Parse(m.Groups["m"].Value);
        return minutes == 0 ? m.Groups["h"].Value : $"{m.Groups["h"].Value} e {minutes}";
    }

    /// <summary>"12,50 €" → "12 euro e 50"; senza centesimi (o con ",00") solo gli euro.</summary>
    private static string Money(string euros, string cents) =>
        cents.Length == 0 || int.Parse(cents) == 0 ? $"{euros} euro" : $"{euros} euro e {int.Parse(cents)}";

    private static string Degrees(string n) => n == "1" ? "1 grado" : $"{n} gradi";

    private static string ExpandDegreeOrOrdinal(Match m)
    {
        var lead = m.Groups["w"].Value;
        var n = m.Groups["n"].Value;
        // L'ordinale si scrive col segno º, che espeak-ng legge "primo", "secondo", ...
        return lead.Length > 0 && OrdinalLeads.Contains(lead.TrimEnd('\'', '’'))
            ? m.Groups["pre"].Value + n + "º"
            : m.Groups["pre"].Value + Degrees(n);
    }

    private static string ExpandUnit(Match m)
    {
        var (one, many) = Units[m.Groups["u"].Value];
        var n = m.Groups["n"].Value;
        return $"{n} {(n == "1" ? one : many)}";
    }

    [GeneratedRegex(@"(?<!\S)[:;]-?[)(DPp](?!\S)")]
    private static partial Regex AsciiSmiley();

    [GeneratedRegex(@"(?<![\p{L}])[nN]r?\.\s*(?=\d)")]
    private static partial Regex NumberSign();

    [GeneratedRegex(@"(?<![\d/.])(?<d>\d{1,2})/(?<m>\d{1,2})/(?<y>\d{4}|\d{2})(?![\d/])")]
    private static partial Regex Date();

    [GeneratedRegex(@"(?<![\d.:,])(?<h>[01]?\d|2[0-3])[:.](?<m>[0-5]\d)(?![\d]|[.:]\d)")]
    private static partial Regex Time();

    [GeneratedRegex(@"€\s*(?<n>\d[\d.]*)(?:,(?<c>\d{1,2}))?(?!\d)")]
    private static partial Regex EuroBefore();

    [GeneratedRegex(@"(?<n>\d[\d.]*)(?:,(?<c>\d{1,2}))?\s*(?:€|euro\b)", RegexOptions.IgnoreCase)]
    private static partial Regex EuroAfter();

    [GeneratedRegex(@"(?<n>\d+)\s*°\s*C\b")]
    private static partial Regex Celsius();

    [GeneratedRegex(@"(?<pre>(?:(?<w>[\p{L}]+['’]?)\s*)?)(?<n>\d+)\s*°")]
    private static partial Regex DegreeOrOrdinal();

    [GeneratedRegex(@"(?<n>\d+(?:[,.]\d+)?)\s*(?<u>mg|kg|km|ml|cl|mm|cm|min|g|l|m|h)(?![\p{L}'’])")]
    private static partial Regex Unit();

    [GeneratedRegex(@"(?<![\d.,])(?:0\d+|\d{" + DigitByDigitLength + @",})(?![\d,]|\.\d)")]
    private static partial Regex LongNumber();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultipleSpaces();
}
