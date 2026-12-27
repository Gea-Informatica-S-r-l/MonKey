using System.Text.Json;

namespace MonKey.Spike.Phrases;

/// <summary>Un gruppo di frasi pronte (es. "Saluti"), nell'ordine scelto dall'utente.</summary>
internal sealed class PhraseGroup
{
    public string Name { get; set; } = "";
    public List<string> Phrases { get; set; } = new();
}

/// <summary>
/// Le frasi pronte dell'utente, in <c>%LOCALAPPDATA%\MonKey\phrases.json</c>. Al primo avvio (file mancante)
/// ci sono alcune frasi di partenza nella lingua dell'interfaccia; un file rovinato non si sovrascrive, si lavora con quelle di
/// partenza solo in memoria, così una modifica a mano sbagliata non fa perdere le frasi.
/// Tiene anche le ultime frasi dette (solo in memoria), per ripeterle dalla barra.
/// </summary>
internal sealed class PhraseBook
{
    // Quante frasi dette ricordare (le mostra la barra in alto della pagina frasi).
    public const int RecentCount = 3;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // Accentate e apostrofi così come sono (non \u00EC): il file si può leggere e correggere a mano.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string? file;
    private readonly bool readOnly;   // file rovinato: non lo si tocca
    private readonly List<string> recent = new();

    private PhraseBook(string? file, List<PhraseGroup> groups, bool readOnly)
    {
        this.file = file;
        Groups = groups;
        this.readOnly = readOnly;
    }

    /// <summary>Dopo ogni modifica dei gruppi o delle frasi dette.</summary>
    public event Action? Changed;

    public IReadOnlyList<PhraseGroup> Groups { get; private set; }

    /// <summary>Le ultime frasi dette, la più recente per prima.</summary>
    public IReadOnlyList<string> Recent => recent;

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonKey", "phrases.json");

    /// <param name="file">File da leggere e su cui salvare; <c>null</c> = solo in memoria.</param>
    /// <param name="language">Lingua delle frasi di partenza (quella dell'interfaccia).</param>
    public static PhraseBook Load(string? file, string language)
    {
        if (file == null) return new PhraseBook(null, StarterGroups(language), readOnly: false);
        if (!File.Exists(file))
        {
            var book = new PhraseBook(file, StarterGroups(language), readOnly: false);
            book.Save();
            return book;
        }
        try
        {
            var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(file), JsonOptions);
            var groups = (data?.Groups ?? [])
                .Where(g => !string.IsNullOrWhiteSpace(g.Name))
                .Select(g => new PhraseGroup
                {
                    Name = g.Name.Trim(),
                    Phrases = (g.Phrases ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList(),
                })
                .ToList();
            var book = new PhraseBook(file, groups, readOnly: false);
            book.UpdateOldStarters();
            return book;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"MonKey: frasi non lette ({e.Message}), uso quelle di partenza");
            return new PhraseBook(file, StarterGroups(language), readOnly: true);
        }
    }

    /// <summary>Ricorda una frase appena detta (in cima; se c'era già, si sposta in cima).</summary>
    public void AddRecent(string phrase)
    {
        phrase = phrase.Trim();
        if (phrase.Length == 0) return;
        recent.Remove(phrase);
        recent.Insert(0, phrase);
        if (recent.Count > RecentCount) recent.RemoveAt(recent.Count - 1);
        Changed?.Invoke();
    }

    /// <summary>
    /// La lingua dell'interfaccia è cambiata: se le frasi sono ancora quelle di partenza della lingua di prima, così
    /// come erano, diventano quelle della lingua nuova. Le frasi scritte o cambiate dall'utente non si toccano.
    /// </summary>
    public void ChangeLanguage(string from, string to)
    {
        if (readOnly || from == to || !SameGroups(Groups, StarterGroups(from))) return;
        Replace(StarterGroups(to));
    }

    /// <summary>
    /// Le frasi di partenza delle versioni fino alla 0.1.4 avevano fra i bisogni anche sete, fame e bagno, tolte perché
    /// possono pesare a chi è alimentato con PEG (chi ne ha bisogno le aggiunge). Se il file ha ancora quelle di allora,
    /// così come erano, diventano quelle di oggi; frasi scritte o cambiate dall'utente non si toccano.
    /// </summary>
    private void UpdateOldStarters()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var old = StarterGroups(language);
            old[1].Phrases.InsertRange(0, language == "it"
                ? ["Ho sete", "Ho fame", "Devo andare in bagno"]
                : ["I'm thirsty", "I'm hungry", "I need to go to the bathroom"]);
            if (SameGroups(Groups, old))
            {
                Replace(StarterGroups(language));
                return;
            }
        }
    }

    private static bool SameGroups(IReadOnlyList<PhraseGroup> a, IReadOnlyList<PhraseGroup> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Name == p.Second.Name && p.First.Phrases.SequenceEqual(p.Second.Phrases));

    /// <summary>Sostituisce tutti i gruppi (lo usa la finestra di modifica) e salva.</summary>
    public void Replace(IEnumerable<PhraseGroup> groups)
    {
        Groups = groups.ToList();
        Save();
        Changed?.Invoke();
    }

    private void Save()
    {
        if (file == null || readOnly) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temp = file + ".tmp";   // prima un file temporaneo, poi lo scambio
            File.WriteAllText(temp, JsonSerializer.Serialize(new Data { Groups = Groups.ToList() }, JsonOptions));
            File.Move(temp, file, overwrite: true);
        }
        catch (IOException) { }                 // le frasi non devono mai bloccare la tastiera
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Frasi di partenza in una lingua (contenuto, non comandi); una lingua senza frasi ha quelle inglesi.</summary>
    private static List<PhraseGroup> StarterGroups(string language) => language switch
    {
        "it" => ItalianStarterGroups(),
        _ => EnglishStarterGroups(),
    };

    private static List<PhraseGroup> EnglishStarterGroups() =>
    [
        new() { Name = "Greetings", Phrases = ["Hi, how are you?", "Good morning, everyone", "Good evening", "Thank you very much", "See you later!", "Nice to meet you"] },
        new() { Name = "Needs", Phrases = ["I'm cold", "I'm hot", "I'd like to rest", "It hurts", "Can you help me, please?"] },
        new() { Name = "Answers", Phrases = ["Yes", "No", "I don't know", "OK", "Sorry, can you repeat that?", "Wait a moment, please"] },
        new() { Name = "About me", Phrases = ["I use this keyboard to speak", "It takes a little patience, thank you", "Can you call someone?"] },
    ];

    private static List<PhraseGroup> ItalianStarterGroups() =>
    [
        new() { Name = "Saluti", Phrases = ["Ciao, come stai?", "Buongiorno a tutti", "Buonasera", "Grazie mille", "A dopo!", "Piacere di conoscerti"] },
        new() { Name = "Bisogni", Phrases = ["Ho freddo", "Ho caldo", "Vorrei riposare", "Mi fa male", "Puoi aiutarmi, per favore?"] },
        new() { Name = "Risposte", Phrases = ["Sì", "No", "Non lo so", "Va bene", "Scusa, puoi ripetere?", "Aspetta un momento, per favore"] },
        new() { Name = "Personali", Phrases = ["Uso questa tastiera per parlare", "Ci vuole un po' di pazienza, grazie", "Puoi chiamare qualcuno?"] },
    ];

    private sealed class Data
    {
        public List<PhraseGroup>? Groups { get; set; }
    }
}
