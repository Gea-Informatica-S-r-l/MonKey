namespace MonKey.Spike.Prediction;

/// <summary>
/// Predizione nella lingua di scrittura scelta col tasto della barra: una <see cref="NGramPredictor"/> per lingua,
/// ognuna con i suoi dizionari (<c>Dictionaries/&lt;lingua&gt;.*</c>) e il suo apprendimento. Chi scrive spesso alterna
/// due lingue: le parole imparate in una non finiscono nei suggerimenti dell'altra.
/// </summary>
/// <remarks>
/// La lingua di partenza si carica subito; le altre la prima volta che si scelgono, in sottofondo (~1,3 s),
/// e poi restano in memoria. Mentre una lingua carica non ci sono suggerimenti e non si impara niente.
/// </remarks>
internal sealed class LanguagePredictor : IWordPredictor
{
    private readonly Dictionary<string, NGramPredictor> loaded = new();
    private readonly HashSet<string> loading = new();
    private readonly SynchronizationContext? ui;
    private string language;

    /// <param name="language">Lingua di partenza, caricata subito.</param>
    public LanguagePredictor(string language)
    {
        ui = SynchronizationContext.Current;
        this.language = language;
        loaded[language] = Create(language);
    }

    /// <summary>Una lingua scelta è pronta (sul thread dell'interfaccia): i suggerimenti possono ripartire.</summary>
    public event Action? Ready;

    /// <summary>Lingua attuale; cambiandola, una lingua non ancora caricata si carica in sottofondo.</summary>
    public string Language
    {
        get => language;
        set
        {
            if (value == language) return;
            language = value;
            if (loaded.ContainsKey(value) || !loading.Add(value)) return;
            Task.Run(() => Create(value)).ContinueWith(t =>
            {
                void Done()
                {
                    loading.Remove(value);
                    if (t.IsCompletedSuccessfully) loaded[value] = t.Result;
                    if (value == language) Ready?.Invoke();
                }
                if (ui != null) ui.Post(_ => Done(), null); else Done();
            }, TaskScheduler.Default);
        }
    }

    private NGramPredictor? Current => loaded.GetValueOrDefault(language);

    public IReadOnlyList<string> Suggest(IReadOnlyList<string> previous, string prefix, int count) =>
        Current?.Suggest(previous, prefix, count) ?? [];

    public void Learn(IReadOnlyList<string> previous, string word) => Current?.Learn(previous, word);

    public void Save()
    {
        foreach (var p in loaded.Values) p.Save();
    }

    /// <summary>
    /// Le parole apprese restano sul PC dell'utente, in un file di testo locale per lingua.
    /// L'italiano tiene il nome di prima (<c>prediction.txt</c>), così non si perde ciò che è già appreso.
    /// </summary>
    public static string LearnedPath(string language) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonKey",
            language == "it" ? "prediction.txt" : $"prediction.{language}.txt");

    private static NGramPredictor Create(string language) => new(
        FrequencyDictionary.Load(FrequencyDictionary.PathFor(language)),
        NGramDictionary.Load(NGramDictionary.PathFor(language)),
        BlockedWords.Load(BlockedWords.PathFor(language)),
        Corrections.Load(Corrections.PathFor(language)),
        LearnedPath(language));
}
