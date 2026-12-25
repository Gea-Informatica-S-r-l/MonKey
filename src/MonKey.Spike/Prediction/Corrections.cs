using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Correzioni di ortografia per la predizione, oggi gli accenti ("perche" -> "perché").
/// Si leggono da <c>Dictionaries/&lt;lingua&gt;.corrections.tsv</c>: <c>forma sbagliata&lt;TAB&gt;forma giusta</c>,
/// una riga di intestazione, <c>#</c> per i commenti.
/// </summary>
internal sealed class Corrections
{
    private readonly Dictionary<string, string> map = new(StringComparer.Ordinal);

    public static readonly Corrections None = new();

    /// <summary>La forma giusta della parola (già in minuscolo), o la parola stessa se non c'è correzione.</summary>
    public string Correct(string word) => map.GetValueOrDefault(word, word);

    public bool TryCorrect(string word, out string corrected) => map.TryGetValue(word, out corrected!);

    /// <summary>L'elenco del file; vuoto se il file manca o non si legge.</summary>
    public static Corrections Load(string path)
    {
        var corrections = new Corrections();
        if (!File.Exists(path)) return corrections;
        try
        {
            foreach (var raw in File.ReadLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split('\t');
                if (parts.Length != 2 || parts[0] == "wrong") continue;   // intestazione o riga malformata
                corrections.map[parts[0]] = parts[1];
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return corrections;
    }

    /// <summary>L'elenco della lingua indicata, accanto all'eseguibile.</summary>
    public static string PathFor(string language) =>
        Path.Combine(AppContext.BaseDirectory, "Dictionaries", language + ".corrections.tsv");
}
