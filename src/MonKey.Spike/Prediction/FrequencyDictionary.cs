using System.Globalization;
using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Legge un dizionario di frequenza nel formato di MonKey (<c>Dictionaries/&lt;lingua&gt;.tsv</c>):
/// UTF-8, TSV con intestazione <c>word&lt;TAB&gt;count</c>, una parola per riga.
/// Il formato è descritto in <c>Dictionaries/SOURCES.md</c>; i file si generano con
/// <c>tools/Convert-FrequencyWords.ps1</c>.
/// </summary>
internal static class FrequencyDictionary
{
    /// <summary>Le parole con le loro occorrenze; vuoto se il file manca o non si legge.</summary>
    public static IReadOnlyList<(string Word, long Count)> Load(string path)
    {
        var words = new List<(string, long)>();
        if (!File.Exists(path)) return words;
        try
        {
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                if (!long.TryParse(line.AsSpan(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
                    continue;   // anche l'intestazione "word<TAB>count" finisce qui
                words.Add((line[..tab], count));
            }
        }
        catch (IOException) { }                 // senza dizionario la predizione impara solo dall'utente
        catch (UnauthorizedAccessException) { }
        return words;
    }

    /// <summary>Il dizionario della lingua indicata, accanto all'eseguibile.</summary>
    public static string PathFor(string language) =>
        Path.Combine(AppContext.BaseDirectory, "Dictionaries", language + ".tsv");
}
