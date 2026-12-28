using System.Text.Json;

namespace MonKey.Spike;

/// <summary>
/// Opzioni dell'utente, salvate in un file JSON locale (<c>%LOCALAPPDATA%\MonKey\settings.json</c>)
/// a ogni modifica. Un file mancante o rovinato vale come opzioni predefinite; i valori fuori dai limiti
/// si riportano dentro, così un file scritto a mano non può rendere la tastiera inutilizzabile.
/// </summary>
internal sealed class Settings
{
    // Altezza della barra dei suggerimenti rispetto a una fila di tasti: predefinita (~14 mm sul 16"),
    // limiti e passo dei tasti − / + della pagina opzioni. Sotto 0,28 i suggerimenti (34 px) non ci stanno più.
    public const double DefaultSuggestionBarHeight = 0.36;
    public const double MinSuggestionBarHeight = 0.28;
    public const double MaxSuggestionBarHeight = 0.8;
    public const double SuggestionBarHeightStep = 0.04;

    // Voce: quella predefinita (identificativo di PiperSpeech), volume a gradini (10 = pieno, rispetto al volume
    // del sistema), velocità fra tre scelte (1 = normale).
    public const string DefaultVoice = "serena";

    // Voce predefinita di ogni lingua, se l'utente non ne ha scelta una (identificativi di PiperSpeech).
    private static readonly Dictionary<string, string> DefaultVoices = new() { ["it"] = DefaultVoice, ["en"] = "cori" };

    /// <summary>
    /// Lingua della voce quando non segue la lingua di scrittura: quella dell'interfaccia. Oggi l'interfaccia è solo
    /// in italiano; quando la lingua si sceglierà nel setup, verrà da lì.
    /// </summary>
    public const string InterfaceLanguage = "it";
    public const int MaxVolume = 10;
    public const int MinVolume = 1;
    public static readonly IReadOnlyList<double> SpeedChoices = [0.8, 1.0, 1.25];

    // Lente: ingrandimenti fra cui scegliere nella scheda tastiera (livello 0 = spenta, 1 = il primo, ...).
    public static readonly IReadOnlyList<double> LensZooms = [1.5, 2.0, 2.5];

    // Lingua di scrittura (predizione e simboli), codice BCP 47 come i dizionari: Dictionaries/<lingua>.tsv.
    public const string DefaultTypingLanguage = "it";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string? file;
    private double suggestionBarHeight = DefaultSuggestionBarHeight;
    private Dictionary<string, string> voices = new();
    private bool voiceFollowsTyping;
    private int volume = MaxVolume;
    private double speed = 1.0;
    private string? keyboardScreen;
    private bool firstRunDone;
    private bool? checkUpdates;
    private int lensLevel;
    private string typingLanguage = DefaultTypingLanguage;

    private Settings(string? file) => this.file = file;

    /// <summary>Dopo ogni modifica, già salvata.</summary>
    public event Action? Changed;

    public double SuggestionBarHeight
    {
        get => suggestionBarHeight;
        set => Set(ref suggestionBarHeight, NormalizeBarHeight(value));
    }

    /// <summary>
    /// La voce parla nella lingua di scrittura (tasto della barra) invece che in quella dell'interfaccia.
    /// Spenta di solito: la voce serve a parlare con chi sta vicino, che parla la lingua di sempre.
    /// </summary>
    public bool VoiceFollowsTyping
    {
        get => voiceFollowsTyping;
        set => Set(ref voiceFollowsTyping, value);
    }

    /// <summary>Lingua in cui parla la voce adesso.</summary>
    public string VoiceLanguage => voiceFollowsTyping ? typingLanguage : InterfaceLanguage;

    /// <summary>Identificativo della voce della lingua in cui parla adesso (es. "serena"); se non esiste, resta muta.</summary>
    public string Voice => VoiceFor(VoiceLanguage);

    /// <summary>La voce scelta per una lingua, o la sua predefinita.</summary>
    public string VoiceFor(string language) =>
        voices.GetValueOrDefault(language) ?? DefaultVoices.GetValueOrDefault(language) ?? DefaultVoice;

    /// <summary>Sceglie la voce di una lingua.</summary>
    public void SetVoice(string language, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || VoiceFor(language) == id) return;
        voices[language] = id;
        Save();
        Changed?.Invoke();
    }

    /// <summary>Da <see cref="MinVolume"/> a <see cref="MaxVolume"/>.</summary>
    public int Volume
    {
        get => volume;
        set => Set(ref volume, Math.Clamp(value, MinVolume, MaxVolume));
    }

    /// <summary>Una di <see cref="SpeedChoices"/>.</summary>
    public double Speed
    {
        get => speed;
        set => Set(ref speed, NearestSpeed(value));
    }

    /// <summary>
    /// Schermo della tastiera come "X,Y,larghezza,altezza" in pixel fisici (scelto al primo avvio); <c>null</c> o uno
    /// schermo che non c'è più = il primo schermo che non è il principale.
    /// </summary>
    public string? KeyboardScreen
    {
        get => keyboardScreen;
        set => Set(ref keyboardScreen, string.IsNullOrWhiteSpace(value) ? null : value);
    }

    /// <summary>Come si scrive uno schermo in <see cref="KeyboardScreen"/>.</summary>
    public static string ScreenKey(Avalonia.PixelRect bounds) =>
        FormattableString.Invariant($"{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}");

    /// <summary>La procedura del primo avvio è finita (schermo, tocco, voce).</summary>
    public bool FirstRunDone
    {
        get => firstRunDone;
        set => Set(ref firstRunDone, value);
    }

    /// <summary>
    /// Controllo automatico degli aggiornamenti scelto dall'utente nelle opzioni; <c>null</c> = non ancora scelto,
    /// vale quello dell'installazione (casella del setup).
    /// </summary>
    public bool? CheckUpdates
    {
        get => checkUpdates;
        set => Set(ref checkUpdates, value);
    }

    /// <summary>Lente: 0 = spenta, poi 1..<see cref="LensZooms"/>.Count.</summary>
    public int LensLevel
    {
        get => lensLevel;
        set => Set(ref lensLevel, Math.Clamp(value, 0, LensZooms.Count));
    }

    /// <summary>Modalità lente: tenendo fermo il dito, la tastiera si ingrandisce attorno a esso.</summary>
    public bool LensOn => lensLevel > 0;

    /// <summary>Quanto ingrandisce la lente (1 se spenta).</summary>
    public double LensZoom => LensOn ? LensZooms[lensLevel - 1] : 1;

    /// <summary>Lingua di scrittura scelta col tasto della barra (es. "it", "en").</summary>
    public string TypingLanguage
    {
        get => typingLanguage;
        set => Set(ref typingLanguage, NormalizeLanguage(value));
    }

    /// <summary>Percorso predefinito del file delle opzioni.</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonKey", "settings.json");

    /// <param name="file">File da leggere e su cui salvare; <c>null</c> = solo in memoria.</param>
    public static Settings Load(string? file)
    {
        var settings = new Settings(file);
        if (file == null || !File.Exists(file)) return settings;
        try
        {
            var data = JsonSerializer.Deserialize<Data>(File.ReadAllText(file), JsonOptions);
            if (data != null)
            {
                settings.suggestionBarHeight = NormalizeBarHeight(data.SuggestionBarHeight);
                settings.voices = data.Voices?.Where(e => !string.IsNullOrWhiteSpace(e.Value))
                    .ToDictionary(e => e.Key, e => e.Value) ?? new();
                // File di una versione precedente: una sola voce, italiana.
                if (!settings.voices.ContainsKey("it") && !string.IsNullOrWhiteSpace(data.Voice)) settings.voices["it"] = data.Voice;
                settings.voiceFollowsTyping = data.VoiceFollowsTyping;
                settings.volume = Math.Clamp(data.Volume, MinVolume, MaxVolume);
                settings.speed = NearestSpeed(data.Speed);
                settings.keyboardScreen = string.IsNullOrWhiteSpace(data.KeyboardScreen) ? null : data.KeyboardScreen;
                settings.firstRunDone = data.FirstRunDone;
                settings.checkUpdates = data.CheckUpdates;
                settings.lensLevel = Math.Clamp(data.LensLevel, 0, LensZooms.Count);
                settings.typingLanguage = NormalizeLanguage(data.TypingLanguage);
            }
        }
        catch (JsonException) { }               // file rovinato: opzioni predefinite
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return settings;
    }

    // Arrotondato: somme ripetute del passo non devono accumulare errori (0,36 + 0,04 = 0,39999…).
    private static double NormalizeBarHeight(double value) =>
        Math.Round(Math.Clamp(value, MinSuggestionBarHeight, MaxSuggestionBarHeight), 2);

    private static string NormalizeLanguage(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DefaultTypingLanguage : value.Trim().ToLowerInvariant();

    private static double NearestSpeed(double value) => SpeedChoices.MinBy(s => Math.Abs(s - value));

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Save();
        Changed?.Invoke();
    }

    private void Save()
    {
        if (file == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // Prima un file temporaneo, poi lo scambio: un'interruzione non lascia un file a metà.
            var temp = file + ".tmp";
            var data = new Data
            {
                SuggestionBarHeight = suggestionBarHeight, Voices = voices, VoiceFollowsTyping = voiceFollowsTyping, Volume = volume, Speed = speed,
                KeyboardScreen = keyboardScreen, FirstRunDone = firstRunDone, CheckUpdates = checkUpdates,
                LensLevel = lensLevel, TypingLanguage = typingLanguage,
            };
            File.WriteAllText(temp, JsonSerializer.Serialize(data, JsonOptions));
            File.Move(temp, file, overwrite: true);
        }
        catch (IOException) { }                 // le opzioni non devono mai bloccare la tastiera
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Contenuto del file. I campi mancanti (file di una versione precedente) restano ai predefiniti.</summary>
    private sealed class Data
    {
        public double SuggestionBarHeight { get; set; } = DefaultSuggestionBarHeight;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? Voice { get; set; }                       // solo lettura: versioni precedenti
        public Dictionary<string, string>? Voices { get; set; }   // lingua -> voce
        public bool VoiceFollowsTyping { get; set; }
        public int Volume { get; set; } = MaxVolume;
        public double Speed { get; set; } = 1.0;
        public string? KeyboardScreen { get; set; }
        public bool FirstRunDone { get; set; }
        public bool? CheckUpdates { get; set; }
        public int LensLevel { get; set; }
        public string? TypingLanguage { get; set; } = DefaultTypingLanguage;
    }
}
