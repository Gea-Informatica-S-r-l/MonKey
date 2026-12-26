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
/// ci sono alcune frasi di partenza in italiano; un file rovinato non si sovrascrive, si lavora con quelle di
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
    public static PhraseBook Load(string? file)
    {
        if (file == null) return new PhraseBook(null, StarterGroups(), readOnly: false);
        if (!File.Exists(file))
        {
            var book = new PhraseBook(file, StarterGroups(), readOnly: false);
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
            return new PhraseBook(file, groups, readOnly: false);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"MonKey: frasi non lette ({e.Message}), uso quelle di partenza");
            return new PhraseBook(file, StarterGroups(), readOnly: true);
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

    /// <summary>Frasi di partenza: contenuto, non comandi (con altre lingue verranno dal file della lingua).</summary>
    private static List<PhraseGroup> StarterGroups() =>
    [
        new() { Name = "Saluti", Phrases = ["Ciao, come stai?", "Buongiorno a tutti", "Buonasera", "Grazie mille", "A dopo!", "Piacere di conoscerti"] },
        new() { Name = "Bisogni", Phrases = ["Ho sete", "Ho fame", "Devo andare in bagno", "Ho freddo", "Ho caldo", "Vorrei riposare", "Mi fa male", "Puoi aiutarmi, per favore?"] },
        new() { Name = "Risposte", Phrases = ["Sì", "No", "Non lo so", "Va bene", "Scusa, puoi ripetere?", "Aspetta un momento, per favore"] },
        new() { Name = "Personali", Phrases = ["Uso questa tastiera per parlare", "Ci vuole un po' di pazienza, grazie", "Puoi chiamare qualcuno?"] },
    ];

    private sealed class Data
    {
        public List<PhraseGroup>? Groups { get; set; }
    }
}
