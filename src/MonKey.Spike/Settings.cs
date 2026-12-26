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

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string? file;
    private double suggestionBarHeight = DefaultSuggestionBarHeight;

    private Settings(string? file) => this.file = file;

    /// <summary>Dopo ogni modifica, già salvata.</summary>
    public event Action? Changed;

    public double SuggestionBarHeight
    {
        get => suggestionBarHeight;
        // Arrotondato: somme ripetute del passo non devono accumulare errori (0,36 + 0,04 = 0,39999…).
        set => Set(ref suggestionBarHeight, Math.Round(Math.Clamp(value, MinSuggestionBarHeight, MaxSuggestionBarHeight), 2));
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
                settings.suggestionBarHeight = Math.Clamp(data.SuggestionBarHeight, MinSuggestionBarHeight, MaxSuggestionBarHeight);
        }
        catch (JsonException) { }               // file rovinato: opzioni predefinite
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return settings;
    }

    private void Set(ref double field, double value)
    {
        if (field == value) return;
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
            File.WriteAllText(temp, JsonSerializer.Serialize(new Data { SuggestionBarHeight = suggestionBarHeight }, JsonOptions));
            File.Move(temp, file, overwrite: true);
        }
        catch (IOException) { }                 // le opzioni non devono mai bloccare la tastiera
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Contenuto del file. I campi mancanti (file di una versione precedente) restano ai predefiniti.</summary>
    private sealed class Data
    {
        public double SuggestionBarHeight { get; set; } = DefaultSuggestionBarHeight;
    }
}
