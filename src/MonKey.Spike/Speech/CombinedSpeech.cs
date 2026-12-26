namespace MonKey.Spike.Speech;

/// <summary>
/// Più motori vocali dietro una sola <see cref="ISpeech"/>: le voci di tutti in un elenco; parla il motore
/// della voce scelta, gli altri tacciono. Oggi Piper e la voce del sistema operativo.
/// </summary>
internal sealed class CombinedSpeech : ISpeech
{
    private readonly ISpeech[] engines;
    private ISpeech? current;
    private string voice = "";

    public CombinedSpeech(params ISpeech[] engines)
    {
        this.engines = engines;
        Voices = engines.SelectMany(e => e.Voices).ToList();
    }

    public IReadOnlyList<VoiceInfo> Voices { get; }

    public string Voice
    {
        get => voice;
        set
        {
            voice = value;
            var engine = engines.FirstOrDefault(e => e.Voices.Any(v => v.Id == value));
            if (engine != current) current?.Stop();
            current = engine;
            // Piper carica la voce in sottofondo appena la riceve: solo il motore della voce scelta la riceve.
            if (engine != null) engine.Voice = value;
        }
    }

    public float Speed
    {
        get => engines[0].Speed;
        set { foreach (var e in engines) e.Speed = value; }
    }

    public float Volume
    {
        get => engines[0].Volume;
        set { foreach (var e in engines) e.Volume = value; }
    }

    public void Speak(string text) => current?.Speak(text);

    public void Stop()
    {
        foreach (var e in engines) e.Stop();
    }

    public void Dispose()
    {
        foreach (var e in engines) e.Dispose();
    }
}
