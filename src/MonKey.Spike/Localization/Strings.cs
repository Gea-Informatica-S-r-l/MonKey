using System.Globalization;

namespace MonKey.Spike.Localization;

/// <summary>
/// Testi dell'interfaccia in una lingua: testi guida delle opzioni, pagine del primo avvio, conferma della chiusura,
/// pagina About. Sui comandi restano simboli e icone: questi testi li spiegano. Per aggiungere una lingua si scrive
/// un'istanza in più e la si mette in <see cref="All"/>; le proprietà sono <c>required</c>, quindi il compilatore
/// segnala i testi mancanti.
/// </summary>
internal sealed class Strings
{
    /// <summary>Codice della lingua (BCP 47, come i dizionari e le voci): "it", "en".</summary>
    public required string Code { get; init; }
    /// <summary>Nome della lingua scritto nella lingua stessa: così ognuno riconosce la sua.</summary>
    public required string NativeName { get; init; }

    // Opzioni: tab e comandi.
    public required string Voice { get; init; }
    public required string Keyboard { get; init; }
    public required string Info { get; init; }
    public required string System { get; init; }
    public required string Done { get; init; }
    public required string Next { get; init; }              // ✓ nel passo voce del primo avvio
    // Scheda voce.
    public required string Volume { get; init; }
    public required string Speed { get; init; }
    public required string Quieter { get; init; }
    public required string Louder { get; init; }
    public required string Try { get; init; }
    public required string WindowsVoice { get; init; }
    public required string FollowTyping { get; init; }
    // Scheda tastiera.
    public required string Bar { get; init; }
    public required string Lower { get; init; }
    public required string Higher { get; init; }
    public required string Lens { get; init; }
    public required string Hold { get; init; }
    public required string Steady { get; init; }
    public required string Shorter { get; init; }
    public required string Longer { get; init; }
    // Scheda sistema.
    public required string SetupRow { get; init; }
    public required string SetupAgain { get; init; }
    public required string AutoCheck { get; init; }
    public required string On { get; init; }
    public required string Off { get; init; }
    public required string Version { get; init; }
    public required string Installed { get; init; }
    public required string Update { get; init; }
    public required string Retry { get; init; }
    public required string Downloading { get; init; }
    public required string Verifying { get; init; }
    public required string Searching { get; init; }
    public required string Search { get; init; }
    public required string UpToDate { get; init; }
    public required string Language { get; init; }

    // Primo avvio.
    public required string ChoiceTitle { get; init; }
    public required string TouchTitle { get; init; }
    public required string WrongTitle { get; init; }        // {0} schermo dove arriva il tocco, {1} schermo scelto
    public required string SuccessTitle { get; init; }
    public required string Pair { get; init; }
    public required string Skip { get; init; }
    public required string ReadyTitle { get; init; }
    public required string ChangeHint { get; init; }        // dopo l'icona ⚙

    // Conferma della chiusura.
    public required string CloseQuestion { get; init; }
    public required string Close { get; init; }
    public required string Cancel { get; init; }

    // Pagina About.
    public required string AboutVersion { get; init; }      // {0} versione
    public required string AboutDescription { get; init; }
    public required string AboutLicense { get; init; }
    public required string AboutLicenseFiles { get; init; }
    public required (string Heading, string[] Lines)[] Credits { get; init; }

    /// <summary>Per le maiuscole dei testi guida.</summary>
    public CultureInfo Culture => CultureInfo.GetCultureInfo(Code);

    public static readonly Strings Italian = new()
    {
        Code = "it",
        NativeName = "Italiano",
        Voice = "Voce",
        Keyboard = "Tastiera",
        Info = "Informazioni",
        System = "Sistema",
        Done = "Fatto",
        Next = "Avanti",
        Volume = "Volume",
        Speed = "Velocità",
        Quieter = "Più piano",
        Louder = "Più forte",
        Try = "Prova",
        WindowsVoice = "Voce di Windows",
        FollowTyping = "Segue la tastiera",
        Bar = "Barra dei suggerimenti",
        Lower = "Più bassa",
        Higher = "Più alta",
        Lens = "Lente",
        Hold = "Tieni premuto",
        Steady = "Mano ferma",
        Shorter = "Meno tempo",
        Longer = "Più tempo",
        SetupRow = "Configurazione",
        SetupAgain = "Rifai la configurazione",
        AutoCheck = "Controllo aggiornamenti",
        On = "Attivo",
        Off = "Spento",
        Version = "Versione",
        Installed = "Installata",
        Update = "Aggiorna",
        Retry = "Riprova",
        Downloading = "Scaricamento",
        Verifying = "Controllo",
        Searching = "Ricerca",
        Search = "Cerca ora",
        UpToDate = "Aggiornato",
        Language = "Lingua",
        ChoiceTitle = "Dove vuoi la tastiera?",
        TouchTitle = "Tocca il cerchio sullo schermo della tastiera",
        WrongTitle = "Il tocco arriva sullo schermo {0} invece che sullo schermo {1}",
        SuccessTitle = "Il tocco funziona",
        Pair = "Abbina il tocco",
        Skip = "Salta",
        ReadyTitle = "MonKey è pronto",
        ChangeHint = "  per cambiare queste scelte",
        CloseQuestion = "Chiudere MonKey?",
        Close = "Chiudi",
        Cancel = "Annulla",
        AboutVersion = "Versione {0} · prototipo",
        AboutDescription = "Tastiera a schermo con tasti grandi, per chi ha difficoltà motorie",
        AboutLicense = "Software libero, licenza GNU GPL-3.0",
        AboutLicenseFiles = "Testi completi delle licenze nella cartella Licenses accanto al programma",
        // Da tenere allineati con Licenses/README.md (e con la versione inglese qui sotto).
        Credits =
        [
            ("Componenti", [".NET · MIT", "Avalonia · MIT", "ONNX Runtime · MIT", "Piper · GPL-3.0", "espeak-ng · GPL-3.0"]),
            ("Dati",
            [
                "FrequencyWords di Hermit Dave, dai sottotitoli di OpenSubtitles 2018 · CC BY-SA 4.0",
                "Frasi di Tatoeba, © gli autori · CC BY 2.0 FR",
                "Parole bloccate inglesi, in parte da LDNOOBW · CC BY 4.0",
            ]),
            ("Voci",
            [
                "Serena, dataset committa/serena-synthetic-it-27h · CC BY 4.0",
                "Riccardo, M-AILABS Speech Dataset · licenza M-AILABS (tipo BSD)",
                "Cori, registrazioni LibriVox, modello di Bryce Beattie · pubblico dominio",
                "Joe, dataset OHF-Voice/voice-datasets · CC0",
            ]),
        ],
    };

    public static readonly Strings English = new()
    {
        Code = "en",
        NativeName = "English",
        Voice = "Voice",
        Keyboard = "Keyboard",
        Info = "About",
        System = "System",
        Done = "Done",
        Next = "Next",
        Volume = "Volume",
        Speed = "Speed",
        Quieter = "Quieter",
        Louder = "Louder",
        Try = "Try",
        WindowsVoice = "Windows voice",
        FollowTyping = "Follows the keyboard",
        Bar = "Suggestion bar",
        Lower = "Lower",
        Higher = "Higher",
        Lens = "Lens",
        Hold = "Hold",
        Steady = "Steady hand",
        Shorter = "Less time",
        Longer = "More time",
        SetupRow = "Setup",
        SetupAgain = "Set up again",
        AutoCheck = "Update check",
        On = "On",
        Off = "Off",
        Version = "Version",
        Installed = "Installed",
        Update = "Update",
        Retry = "Retry",
        Downloading = "Downloading",
        Verifying = "Checking",
        Searching = "Searching",
        Search = "Check now",
        UpToDate = "Up to date",
        Language = "Language",
        ChoiceTitle = "Where do you want the keyboard?",
        TouchTitle = "Touch the circle on the keyboard screen",
        WrongTitle = "Touch arrives on screen {0} instead of screen {1}",
        SuccessTitle = "Touch works",
        Pair = "Pair touch",
        Skip = "Skip",
        ReadyTitle = "MonKey is ready",
        ChangeHint = "  to change these choices",
        CloseQuestion = "Close MonKey?",
        Close = "Close",
        Cancel = "Cancel",
        AboutVersion = "Version {0} · prototype",
        AboutDescription = "On-screen keyboard with large keys, for people with motor impairments",
        AboutLicense = "Free software, GNU GPL-3.0 license",
        AboutLicenseFiles = "Full license texts in the Licenses folder next to the program",
        Credits =
        [
            ("Components", [".NET · MIT", "Avalonia · MIT", "ONNX Runtime · MIT", "Piper · GPL-3.0", "espeak-ng · GPL-3.0"]),
            ("Data",
            [
                "FrequencyWords by Hermit Dave, from OpenSubtitles 2018 subtitles · CC BY-SA 4.0",
                "Tatoeba sentences, © the authors · CC BY 2.0 FR",
                "English blocked words, partly from LDNOOBW · CC BY 4.0",
            ]),
            ("Voices",
            [
                "Serena, dataset committa/serena-synthetic-it-27h · CC BY 4.0",
                "Riccardo, M-AILABS Speech Dataset · M-AILABS license (BSD-like)",
                "Cori, LibriVox recordings, model by Bryce Beattie · public domain",
                "Joe, dataset OHF-Voice/voice-datasets · CC0",
            ]),
        ],
    };

    /// <summary>Le lingue dell'interfaccia, nell'ordine dei tasti delle opzioni.</summary>
    public static readonly IReadOnlyList<Strings> All = [Italian, English];

    /// <summary>Lingua usata quella del sistema non c'è fra le disponibili.</summary>
    public const string FallbackLanguage = "en";

    /// <summary>Testi della lingua dell'interfaccia scelta (lo aggiorna <see cref="Settings"/>).</summary>
    public static Strings Current { get; private set; } = Italian;

    /// <summary>I testi di una lingua; una lingua sconosciuta dà quelli di <see cref="FallbackLanguage"/>.</summary>
    public static Strings For(string? code) =>
        All.FirstOrDefault(s => s.Code == code) ?? All.First(s => s.Code == FallbackLanguage);

    public static bool IsSupported(string? code) => All.Any(s => s.Code == code);

    internal static void SetCurrent(string code) => Current = For(code);

    /// <summary>La lingua di Windows, se c'è fra quelle dell'interfaccia; altrimenti <see cref="FallbackLanguage"/>.</summary>
    public static string SystemLanguage()
    {
        var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return IsSupported(code) ? code : FallbackLanguage;
    }
}
