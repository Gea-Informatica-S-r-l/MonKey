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
    public const int MaxVolume = 10;
    public const int MinVolume = 1;
    public static readonly IReadOnlyList<double> SpeedChoices = [0.8, 1.0, 1.25];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string? file;
    private double suggestionBarHeight = DefaultSuggestionBarHeight;
    private string voice = DefaultVoice;
    private int volume = MaxVolume;
    private double speed = 1.0;

    private Settings(string? file) => this.file = file;

    /// <summary>Dopo ogni modifica, già salvata.</summary>
    public event Action? Changed;

    public double SuggestionBarHeight
    {
        get => suggestionBarHeight;
        set => Set(ref suggestionBarHeight, NormalizeBarHeight(value));
    }

    /// <summary>Identificativo della voce (es. "serena"); se non esiste, la voce resta muta.</summary>
    public string Voice
    {
        get => voice;
        set => Set(ref voice, string.IsNullOrWhiteSpace(value) ? DefaultVoice : value);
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
                settings.voice = string.IsNullOrWhiteSpace(data.Voice) ? DefaultVoice : data.Voice;
                settings.volume = Math.Clamp(data.Volume, MinVolume, MaxVolume);
                settings.speed = NearestSpeed(data.Speed);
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
            var data = new Data { SuggestionBarHeight = suggestionBarHeight, Voice = voice, Volume = volume, Speed = speed };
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
        public string? Voice { get; set; } = DefaultVoice;
        public int Volume { get; set; } = MaxVolume;
        public double Speed { get; set; } = 1.0;
    }
}
