namespace MonKey.Spike.Speech;

/// <summary>
/// Uscita audio dalle casse del PC: suona blocchi mono uno dopo l'altro, senza attese fra un blocco e il successivo.
/// Una per piattaforma (Windows: waveOut; macOS, più avanti: AVAudioEngine o AudioQueue).
/// </summary>
internal interface IAudioOutput : IDisposable
{
    /// <summary>Accoda un blocco (campioni float in [-1, 1]); parte appena finiti quelli prima.</summary>
    void Enqueue(float[] samples, int sampleRate);

    /// <summary>Interrompe subito e butta i blocchi in coda.</summary>
    void Stop();
}
