using System.Globalization;
using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Coppie e terne di parole di partenza per la parola successiva, da <c>Dictionaries/&lt;lingua&gt;.ngrams.tsv</c>:
/// TSV con intestazione <c>context&lt;TAB&gt;word&lt;TAB&gt;count</c>, dove il contesto è una parola o due
/// separate da uno spazio. Si genera con <c>tools/Build-TatoebaNGrams.py</c>.
/// </summary>
internal static class NGramDictionary
{
    /// <summary>Le righe del file; nessuna se il file manca o non si legge (la predizione funziona lo stesso).</summary>
    public static List<(string Context, string Word, long Count)> Load(string path)
    {
        var entries = new List<(string, string, long)>();
        if (!File.Exists(path)) return entries;
        try
        {
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                var parts = line.Split('\t');
                // L'intestazione non ha un numero nell'ultima colonna e si scarta da sola.
                if (parts.Length == 3 && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                    entries.Add((parts[0], parts[1], n));
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return entries;
    }

    /// <summary>Il file della lingua indicata, accanto all'eseguibile.</summary>
    public static string PathFor(string language) =>
        Path.Combine(AppContext.BaseDirectory, "Dictionaries", language + ".ngrams.tsv");
}
