using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Parole che la predizione non propone mai: volgarità, bestemmie, insulti discriminatori.
/// Si leggono da <c>Dictionaries/&lt;lingua&gt;.blocked.txt</c>: una parola per riga, <c>#</c> per i commenti,
/// <c>*</c> finale per bloccare tutte le parole che iniziano così.
/// </summary>
internal sealed class BlockedWords
{
    private readonly HashSet<string> exact = new(StringComparer.Ordinal);
    private readonly List<string> prefixes = new();

    public static readonly BlockedWords None = new();

    public bool Contains(string word) =>
        exact.Contains(word) || prefixes.Exists(p => word.StartsWith(p, StringComparison.Ordinal));

    /// <summary>L'elenco del file; vuoto se il file manca o non si legge.</summary>
    public static BlockedWords Load(string path)
    {
        var blocked = new BlockedWords();
        if (!File.Exists(path)) return blocked;
        try
        {
            foreach (var raw in File.ReadLines(path, Encoding.UTF8))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line.EndsWith('*')) blocked.prefixes.Add(line[..^1]);
                else blocked.exact.Add(line);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return blocked;
    }

    /// <summary>L'elenco della lingua indicata, accanto all'eseguibile.</summary>
    public static string PathFor(string language) =>
        Path.Combine(AppContext.BaseDirectory, "Dictionaries", language + ".blocked.txt");
}
