namespace MonKey.Spike.Speech;

/// <summary>
/// Una voce che MonKey sa usare; <see cref="Available"/> è falso se mancano i suoi file.
/// <see cref="System"/>: voce del sistema operativo (la pagina opzioni le mette tutte in una casella).
/// <see cref="Language"/>: lingua in cui parla (codice come le lingue di scrittura, es. "it", "en").
/// </summary>
internal sealed record VoiceInfo(string Id, string Name, bool Available, string Language, bool System = false);

/// <summary>
/// La voce di MonKey (per chi non riesce a parlare): legge un testo dalle casse del PC.
/// Dietro questa interfaccia ci sono Piper e, come ripiego, le voci del sistema operativo (<see cref="CombinedSpeech"/>).
/// </summary>
internal interface ISpeech : IDisposable
{
    IReadOnlyList<VoiceInfo> Voices { get; }

    /// <summary>Voce scelta (<see cref="VoiceInfo.Id"/>). Cambiandola, la nuova si carica in sottofondo.</summary>
    string Voice { get; set; }

    /// <summary>1 = normale; più alto = più veloce.</summary>
    float Speed { get; set; }

    /// <summary>Da 0 a 1, rispetto al volume del sistema.</summary>
    float Volume { get; set; }

    /// <summary>Legge il testo, una frase dopo l'altra; interrompe quello che stava leggendo.</summary>
    void Speak(string text);

    void Stop();
}
