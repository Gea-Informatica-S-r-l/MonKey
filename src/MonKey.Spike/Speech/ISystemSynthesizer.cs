namespace MonKey.Spike.Speech;

/// <summary>
/// Le voci del sistema operativo, come ripiego a Piper: una per piattaforma
/// (Windows: SAPI con le voci di Windows; macOS, più avanti: AVSpeechSynthesizer).
/// </summary>
internal interface ISystemSynthesizer
{
    /// <summary>Voci nella lingua di MonKey: identificativo (stabile, si salva nelle opzioni) e nome breve da mostrare.</summary>
    IReadOnlyList<(string Id, string Name)> Voices { get; }

    /// <summary>Tutto il testo in una volta, come audio mono in [-1, 1]. Lento solo per testi lunghi (~20 ms a frase).</summary>
    float[] Synthesize(string voiceId, string text, float speed, out int sampleRate);
}
