using System.Globalization;
using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Predizione a n-grammi, senza dipendenze esterne.
/// <list type="bullet">
/// <item>Completamento: le parole del vocabolario (un albero ordinato, ricerca per prefisso)
/// ordinate per punteggio.</item>
/// <item>Parola successiva: le parole che l'utente ha scritto dopo le due precedenti (trigrammi)
/// o dopo la precedente (bigrammi); in mancanza, le più frequenti.</item>
/// <item>Apprendimento personale: i conteggi dell'utente pesano molto più della lista di partenza
/// e si salvano in un file di testo locale.</item>
/// </list>
/// </summary>
internal sealed class NGramPredictor : IWordPredictor
{
    // Pesi del punteggio: il contesto conta più della frequenza generica.
    private const double TrigramWeight = 100;
    private const double BigramWeight = 10;
    private const double UserWeight = 20;   // una parola scritta dall'utente vale 20 punti di frequenza di partenza
    private const int SaveEvery = 20;       // salva ogni tot parole apprese (e alla chiusura)
    private const int MinWordLength = 2;
    private const int MaxWordLength = 30;

    private const double SeedScale = 1000;  // la parola più frequente del dizionario vale 1000 punti
    private const int TopSeedWords = 30;    // le più frequenti, proposte come parola successiva in mancanza di contesto

    private readonly SortedSet<string> vocabulary = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> seed = new();
    private readonly List<string> topSeed = new();
    private readonly Dictionary<string, int> user = new();
    private readonly Dictionary<string, Dictionary<string, int>> bigrams = new();
    private readonly Dictionary<(string, string), Dictionary<string, int>> trigrams = new();
    private readonly string? file;
    private readonly BlockedWords blocked;
    private int unsaved;

    /// <param name="dictionary">Dizionario di frequenza della lingua (parola, occorrenze).</param>
    /// <param name="blocked">Parole da non proporre mai, nemmeno se l'utente le ha scritte.</param>
    /// <param name="file">Dove salvare l'apprendimento; null = non salvare.</param>
    public NGramPredictor(IEnumerable<(string Word, long Count)> dictionary, BlockedWords blocked, string? file)
    {
        this.blocked = blocked;
        var words = dictionary.Where(e => e.Count > 0 && IsWord(e.Word) && !blocked.Contains(Normalize(e.Word))).ToList();
        double max = words.Count > 0 ? words.Max(e => e.Count) : 1;
        foreach (var (word, count) in words)
        {
            var w = Normalize(word);
            seed[w] = seed.GetValueOrDefault(w) + SeedScale * count / max;
            vocabulary.Add(w);
        }
        topSeed.AddRange(seed.OrderByDescending(e => e.Value).Take(TopSeedWords).Select(e => e.Key));
        this.file = file;
        Load();
    }

    public IReadOnlyList<string> Suggest(IReadOnlyList<string> previous, string prefix, int count)
    {
        prefix = Normalize(prefix);
        var p1 = previous.Count >= 1 ? Normalize(previous[^1]) : null;
        var p2 = previous.Count >= 2 ? Normalize(previous[^2]) : null;

        IEnumerable<string> candidates;
        if (prefix.Length > 0)
        {
            candidates = vocabulary.GetViewBetween(prefix, prefix + char.MaxValue).Where(w => w != prefix);
        }
        else
        {
            // Parola successiva: prima ciò che segue il contesto, poi le più frequenti.
            var context = new HashSet<string>();
            if (p1 != null && bigrams.TryGetValue(p1, out var after1)) context.UnionWith(after1.Keys);
            if (p2 != null && p1 != null && trigrams.TryGetValue((p2, p1), out var after2)) context.UnionWith(after2.Keys);
            candidates = context.Count >= count
                ? context
                : context.Concat(topSeed).Concat(user.OrderByDescending(e => e.Value).Take(TopSeedWords).Select(e => e.Key));
        }

        return candidates
            .Distinct()
            .Where(w => !blocked.Contains(w))   // anche le parole apprese dall'utente
            .OrderByDescending(w => Score(p2, p1, w))
            .ThenBy(w => w, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }

    public void Learn(IReadOnlyList<string> previous, string word)
    {
        word = Normalize(word);
        if (!IsWord(word)) return;

        vocabulary.Add(word);
        Increment(user, word);

        var p1 = previous.Count >= 1 ? Normalize(previous[^1]) : null;
        var p2 = previous.Count >= 2 ? Normalize(previous[^2]) : null;
        if (p1 != null && IsContext(p1))
        {
            Increment(Follow(bigrams, p1), word);
            if (p2 != null && IsContext(p2)) Increment(Follow(trigrams, (p2, p1)), word);
        }

        if (++unsaved >= SaveEvery) Save();
    }

    public void Save()
    {
        if (file == null || unsaved == 0) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var text = new StringBuilder();
            foreach (var (w, n) in user) text.Append("1 ").Append(w).Append(' ').Append(n).Append('\n');
            foreach (var (a, next) in bigrams)
                foreach (var (w, n) in next) text.Append("2 ").Append(a).Append(' ').Append(w).Append(' ').Append(n).Append('\n');
            foreach (var ((a, b), next) in trigrams)
                foreach (var (w, n) in next) text.Append("3 ").Append(a).Append(' ').Append(b).Append(' ').Append(w).Append(' ').Append(n).Append('\n');
            File.WriteAllText(file, text.ToString(), Encoding.UTF8);
            unsaved = 0;
        }
        catch (IOException) { }                 // la predizione non deve mai bloccare la tastiera
        catch (UnauthorizedAccessException) { }
    }

    // --- Interni -------------------------------------------------------------

    private double Score(string? p2, string? p1, string w)
    {
        double score = Frequency(w);
        if (p1 != null && bigrams.TryGetValue(p1, out var b) && b.TryGetValue(w, out var nb)) score += BigramWeight * nb * UserWeight;
        if (p2 != null && p1 != null && trigrams.TryGetValue((p2, p1), out var t) && t.TryGetValue(w, out var nt))
            score += TrigramWeight * nt * UserWeight;
        return score;
    }

    private double Frequency(string w) =>
        seed.GetValueOrDefault(w) + UserWeight * user.GetValueOrDefault(w);

    private void Load()
    {
        if (file == null || !File.Exists(file)) return;
        try
        {
            foreach (var line in File.ReadLines(file, Encoding.UTF8))
            {
                var parts = line.Split(' ');
                if (parts.Length < 3 || !int.TryParse(parts[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var n)) continue;
                switch (parts[0])
                {
                    case "1" when parts.Length == 3:
                        user[parts[1]] = n;
                        vocabulary.Add(parts[1]);
                        break;
                    case "2" when parts.Length == 4:
                        Follow(bigrams, parts[1])[parts[2]] = n;
                        break;
                    case "3" when parts.Length == 5:
                        Follow(trigrams, (parts[1], parts[2]))[parts[3]] = n;
                        break;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static Dictionary<string, int> Follow<TKey>(Dictionary<TKey, Dictionary<string, int>> table, TKey key)
        where TKey : notnull
    {
        if (!table.TryGetValue(key, out var next)) table[key] = next = new Dictionary<string, int>();
        return next;
    }

    private static void Increment(Dictionary<string, int> counts, string word) =>
        counts[word] = counts.GetValueOrDefault(word) + 1;

    private static string Normalize(string word) => word.ToLower(CultureInfo.GetCultureInfo("it-IT"));

    /// <summary>Solo lettere, lunghezza ragionevole: niente numeri, codici o frammenti.</summary>
    private static bool IsWord(string word) =>
        word.Length is >= MinWordLength and <= MaxWordLength && word.All(char.IsLetter);

    /// <summary>Come contesto valgono anche le parole di una lettera ("vado a casa", "io e te").</summary>
    private static bool IsContext(string word) =>
        word.Length is >= 1 and <= MaxWordLength && word.All(char.IsLetter);
}
