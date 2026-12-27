namespace MonKey.Spike.Update;

/// <summary>
/// L'installazione di MonKey vista dagli aggiornamenti, per piattaforma (Windows: setup Inno in Program Files).
/// </summary>
internal interface IInstallation
{
    /// <summary>MonKey gira dalla cartella dove l'ha messo il setup (non da una cartella di sviluppo).</summary>
    bool IsInstalled { get; }

    /// <summary>Controllo automatico degli aggiornamenti scelto nel setup, se l'utente non ha scelto nelle opzioni.</summary>
    bool CheckUpdatesByDefault { get; }

    /// <summary>Lingua dell'interfaccia scelta nel setup ("it", "en"); <c>null</c> se MonKey non è installato dal setup.</summary>
    string? Language { get; }

    /// <summary>Nome del file del setup nelle release (es. MonKey-Setup-0.2.0.exe) per una versione.</summary>
    string SetupFileName(Version version);

    /// <summary>
    /// Avvia il setup scaricato perché aggiorni MonKey in silenzio e lo riapra. Chiede il permesso di amministratore;
    /// <c>false</c> se non è partito (permesso negato). Se è partito, MonKey deve chiudersi.
    /// </summary>
    bool StartSetup(string setupFile);
}
