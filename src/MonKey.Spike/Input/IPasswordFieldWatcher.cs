namespace MonKey.Spike.Input;

/// <summary>
/// Dice se il campo di testo col fuoco, nell'applicazione dove si scrive, è un campo password: lì MonKey non impara
/// e non suggerisce. Un'implementazione per piattaforma (Windows: UI Automation; macOS: AXSecureTextField).
/// Se l'applicazione non lo dice, il campo vale come normale.
/// </summary>
internal interface IPasswordFieldWatcher : IDisposable
{
    /// <summary>Si è entrati (<c>true</c>) o usciti da un campo password. Arriva da un altro thread.</summary>
    event Action<bool>? Changed;

    void Start();
}
