using System.Diagnostics;

namespace MonKey.Spike.Speech;

/// <summary>
/// Voce del sistema operativo (ripiego a Piper): sintesi del testo intero su un altro thread, poi all'uscita audio.
/// Le voci sono "di sistema" (<see cref="VoiceInfo.System"/>): la pagina opzioni le mette tutte in una casella.
/// </summary>
internal sealed class SystemSpeech : ISpeech
{
    private readonly ISystemSynthesizer synthesizer;
    private readonly IAudioOutput output;
    private readonly Lock gate = new();
    private CancellationTokenSource speaking = new();

    private readonly string language;

    /// <param name="language">Lingua delle voci del sintetizzatore (es. "it"), per il testo prima della sintesi.</param>
    public SystemSpeech(ISystemSynthesizer synthesizer, IAudioOutput output, string language)
    {
        this.synthesizer = synthesizer;
        this.output = output;
        this.language = language;
        Voices = synthesizer.Voices.Select(v => new VoiceInfo(v.Id, v.Name, true, language, System: true)).ToList();
    }

    public IReadOnlyList<VoiceInfo> Voices { get; }

    public string Voice { get; set; } = "";

    public float Speed { get; set; } = 1f;

    public float Volume { get; set; } = 1f;

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || Voices.All(v => v.Id != Voice)) return;
        CancellationToken token;
        lock (gate)
        {
            Stop();
            token = speaking.Token;
        }

        string voice = Voice;
        float speed = Speed, volume = Volume;
        _ = Task.Run(() =>
        {
            try
            {
                var audio = synthesizer.Synthesize(voice, TextNormalizer.Normalize(language, text), speed, out int sampleRate);
                if (token.IsCancellationRequested || audio.Length == 0) return;
                // Come Piper: il picco al volume scelto, così passando da una voce all'altra il volume non cambia.
                float max = audio.Max(Math.Abs);
                float gain = max < 1e-6f ? 0 : volume / max;
                for (int i = 0; i < audio.Length; i++) audio[i] *= gain;
                output.Enqueue(audio, sampleRate);
            }
            catch (Exception e)
            {
                Debug.WriteLine($"MonKey: voce di sistema non riuscita: {e}");   // la voce non deve mai bloccare la tastiera
            }
        }, token);
    }

    public void Stop()
    {
        lock (gate)
        {
            speaking.Cancel();
            speaking = new CancellationTokenSource();
            output.Stop();
        }
    }

    public void Dispose()
    {
        Stop();
        output.Dispose();
    }
}
