using System.Globalization;
using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Predizione a n-grammi, senza dipendenze esterne.
/// <list type="bullet">
/// <item>Completamento: le parole del vocabolario (un albero ordinato, ricerca per prefisso)
/// ordinate per punteggio.</item>
/// <item>Parola successiva: le parole viste dopo le due precedenti (trigrammi) o dopo la precedente
/// (bigrammi); in mancanza, le più frequenti.</item>
/// <item>Apprendimento personale: i conteggi dell'utente si salvano in un file di testo locale.</item>
/// </list>
/// L'ordine dei suggerimenti, a tre livelli:
/// <list type="number">
/// <item>ciò che l'utente ha già scritto dopo le parole precedenti, anche una volta sola;</item>
/// <item>ciò che segue le parole precedenti nelle frasi di partenza (Tatoeba);</item>
/// <item>la frequenza generica (dizionario più parole dell'utente), che decide anche a parità.</item>
/// </list>
/// </summary>
internal sealed class NGramPredictor : IWordPredictor
{
    // Dentro ogni livello di contesto, seguire due parole conta 10 volte più che seguirne una.
    private const double TrigramWeight = 10;
    private const double BigramWeight = 1;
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
    // Contesti di partenza: probabilità della parola successiva (occorrenze / totale del contesto).
    private readonly Dictionary<string, Dictionary<string, float>> seedBigrams = new();
    private readonly Dictionary<(string, string), Dictionary<string, float>> seedTrigrams = new();
    private readonly string? file;
    private readonly BlockedWords blocked;
    private readonly Corrections corrections;
    private int unsaved;

    /// <param name="dictionary">Dizionario di frequenza della lingua (parola, occorrenze).</param>
    /// <param name="contexts">Coppie e terne di partenza: contesto di 1 o 2 parole, parola successiva, occorrenze.</param>
    /// <param name="blocked">Parole da non proporre mai, nemmeno se l'utente le ha scritte.</param>
    /// <param name="corrections">Forme sbagliate (es. senza accento) da contare come quelle giuste.</param>
    /// <param name="file">Dove salvare l'apprendimento; null = non salvare.</param>
    public NGramPredictor(IEnumerable<(string Word, long Count)> dictionary,
        IEnumerable<(string Context, string Word, long Count)> contexts,
        BlockedWords blocked, Corrections corrections, string? file)
    {
        this.blocked = blocked;
        this.corrections = corrections;
        // Le occorrenze di "perche" si sommano a "perché": la forma sbagliata sparisce dal vocabolario.
        var words = dictionary
            .Where(e => e.Count > 0 && IsWord(e.Word))
            .Select(e => (Word: Clean(e.Word), e.Count))
            .Where(e => !blocked.Contains(e.Word))
            .ToList();
        double max = words.Count > 0 ? words.GroupBy(e => e.Word).Max(g => g.Sum(e => e.Count)) : 1;
        foreach (var (w, count) in words)
        {
            seed[w] = seed.GetValueOrDefault(w) + SeedScale * count / max;
            vocabulary.Add(w);
        }
        topSeed.AddRange(seed.OrderByDescending(e => e.Value).Take(TopSeedWords).Select(e => e.Key));
        LoadContexts(contexts);
        this.file = file;
        Load();
    }

    /// <summary>Conteggi -> probabilità per contesto, così contesti molto e poco frequenti si confrontano.</summary>
    private void LoadContexts(IEnumerable<(string Context, string Word, long Count)> contexts)
    {
        var bi = new Dictionary<string, Dictionary<string, long>>();
        var tri = new Dictionary<(string, string), Dictionary<string, long>>();
        foreach (var (context, word, count) in contexts)
        {
            if (count <= 0 || !IsWord(word)) continue;
            var w = Clean(word);
            var parts = context.Split(' ');
            if (parts.Length == 1 && IsContext(parts[0]))
                AddCount(FollowAny(bi, Clean(parts[0])), w, count);
            else if (parts.Length == 2 && IsContext(parts[0]) && IsContext(parts[1]))
                AddCount(FollowAny(tri, (Clean(parts[0]), Clean(parts[1]))), w, count);
        }
        foreach (var (key, next) in bi) seedBigrams[key] = Probabilities(next);
        foreach (var (key, next) in tri) seedTrigrams[key] = Probabilities(next);
    }

    private static Dictionary<string, float> Probabilities(Dictionary<string, long> counts)
    {
        double total = counts.Values.Sum();
        return counts.ToDictionary(e => e.Key, e => (float)(e.Value / total));
    }

    public IReadOnlyList<string> Suggest(IReadOnlyList<string> previous, string prefix, int count)
    {
        prefix = Normalize(prefix);
        var p1 = previous.Count >= 1 ? Clean(previous[^1]) : null;
        var p2 = previous.Count >= 2 ? Clean(previous[^2]) : null;

        IEnumerable<string> candidates;
        if (prefix.Length > 0)
        {
            candidates = vocabulary.GetViewBetween(prefix, prefix + char.MaxValue).Where(w => w != prefix);
            // Parola scritta per intero nella forma sbagliata: la giusta va prima di tutto ("perche" -> "perché").
            if (corrections.TryCorrect(prefix, out var corrected) && !blocked.Contains(corrected))
                return Rank(candidates.Where(w => w != corrected), p2, p1)
                    .Take(count - 1)
                    .Prepend(corrected)
                    .ToList();
        }
        else
        {
            // Parola successiva: ciò che segue il contesto (dell'utente e di partenza), poi le più frequenti.
            var context = new HashSet<string>();
            if (p1 != null)
            {
                if (bigrams.TryGetValue(p1, out var u1)) context.UnionWith(u1.Keys);
                if (seedBigrams.TryGetValue(p1, out var s1)) context.UnionWith(s1.Keys);
                if (p2 != null)
                {
                    if (trigrams.TryGetValue((p2, p1), out var u2)) context.UnionWith(u2.Keys);
                    if (seedTrigrams.TryGetValue((p2, p1), out var s2)) context.UnionWith(s2.Keys);
                }
            }
            candidates = context.Count >= count
                ? context
                : context.Concat(topSeed).Concat(user.OrderByDescending(e => e.Value).Take(TopSeedWords).Select(e => e.Key));
        }

        return Rank(candidates.Distinct(), p2, p1).Take(count).ToList();
    }

    /// <summary>I tre livelli dell'ordine (vedi la descrizione della classe); le parole escluse spariscono.</summary>
    private IEnumerable<string> Rank(IEnumerable<string> candidates, string? p2, string? p1) =>
        candidates
            .Where(w => !blocked.Contains(w))   // anche le parole apprese dall'utente
            .OrderByDescending(w => UserContext(p2, p1, w))
            .ThenByDescending(w => SeedContext(p2, p1, w))
            .ThenByDescending(Frequency)
            .ThenBy(w => w, StringComparer.Ordinal);

    public void Learn(IReadOnlyList<string> previous, string word)
    {
        if (!IsWord(word)) return;
        word = Clean(word);   // "perche" scritto lettera per lettera si impara come "perché"

        vocabulary.Add(word);
        Increment(user, word);

        var p1 = previous.Count >= 1 ? Clean(previous[^1]) : null;
        var p2 = previous.Count >= 2 ? Clean(previous[^2]) : null;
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

    /// <summary>Quante volte l'utente ha scritto <paramref name="w"/> dopo le parole precedenti.</summary>
    private double UserContext(string? p2, string? p1, string w)
    {
        if (p1 == null) return 0;
        double score = 0;
        if (bigrams.TryGetValue(p1, out var b) && b.TryGetValue(w, out var nb)) score += BigramWeight * nb;
        if (p2 != null && trigrams.TryGetValue((p2, p1), out var t) && t.TryGetValue(w, out var nt)) score += TrigramWeight * nt;
        return score;
    }

    /// <summary>Probabilità di <paramref name="w"/> dopo le parole precedenti, nelle frasi di partenza.</summary>
    private double SeedContext(string? p2, string? p1, string w)
    {
        if (p1 == null) return 0;
        double score = 0;
        if (seedBigrams.TryGetValue(p1, out var b) && b.TryGetValue(w, out var pb)) score += BigramWeight * pb;
        if (p2 != null && seedTrigrams.TryGetValue((p2, p1), out var t) && t.TryGetValue(w, out var pt)) score += TrigramWeight * pt;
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
                // Le parole salvate prima di una correzione si uniscono alla forma giusta (e il file si riscrive).
                var words = parts[1..^1];
                var fixedWords = words.Select(corrections.Correct).ToArray();
                if (!words.SequenceEqual(fixedWords)) unsaved++;
                switch (parts[0])
                {
                    case "1" when parts.Length == 3:
                        Add(user, fixedWords[0], n);
                        vocabulary.Add(fixedWords[0]);
                        break;
                    case "2" when parts.Length == 4:
                        Add(Follow(bigrams, fixedWords[0]), fixedWords[1], n);
                        break;
                    case "3" when parts.Length == 5:
                        Add(Follow(trigrams, (fixedWords[0], fixedWords[1])), fixedWords[2], n);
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

    private static Dictionary<string, long> FollowAny<TKey>(Dictionary<TKey, Dictionary<string, long>> table, TKey key)
        where TKey : notnull
    {
        if (!table.TryGetValue(key, out var next)) table[key] = next = new Dictionary<string, long>();
        return next;
    }

    private static void AddCount(Dictionary<string, long> counts, string word, long n) =>
        counts[word] = counts.GetValueOrDefault(word) + n;

    private static void Increment(Dictionary<string, int> counts, string word) => Add(counts, word, 1);

    private static void Add(Dictionary<string, int> counts, string word, int n) =>
        counts[word] = counts.GetValueOrDefault(word) + n;

    private static string Normalize(string word) => word.ToLower(CultureInfo.GetCultureInfo("it-IT"));

    /// <summary>Minuscolo e nella forma corretta: come si conta e si salva ogni parola.</summary>
    private string Clean(string word) => corrections.Correct(Normalize(word));

    /// <summary>Solo lettere, lunghezza ragionevole: niente numeri, codici o frammenti.</summary>
    private static bool IsWord(string word) =>
        word.Length is >= MinWordLength and <= MaxWordLength && word.All(char.IsLetter);

    /// <summary>Come contesto valgono anche le parole di una lettera ("vado a casa", "io e te").</summary>
    private static bool IsContext(string word) =>
        word.Length is >= 1 and <= MaxWordLength && word.All(char.IsLetter);
}
