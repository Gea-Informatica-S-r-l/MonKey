using System.Diagnostics;

namespace MonKey.Spike.Speech;

/// <summary>
/// Voce con Piper, direttamente in .NET (ONNX Runtime + espeak-ng): niente Python, niente processo separato.
/// La voce scelta si carica in sottofondo (circa un secondo) e resta in memoria; la sintesi va frase per frase,
/// così la prima frase suona mentre si calcola la seconda.
/// </summary>
internal sealed class PiperSpeech : ISpeech
{
    // Voci conosciute: identificativo (salvato nelle opzioni), nome mostrato, file in Voices/ senza estensione, lingua.
    private static readonly (string Id, string Name, string File, string Language)[] Catalog =
    [
        ("serena", "Serena", "it_IT-serena-high", "it"),
        ("riccardo", "Riccardo", "it_IT-riccardo-x_low", "it"),
        ("cori", "Cori", "en_GB-cori-high", "en"),
        ("joe", "Joe", "en_US-joe-medium", "en"),
    ];

    private readonly string voicesDir;
    private readonly string espeakDataDir;
    private readonly IAudioOutput output;
    private readonly Lock gate = new();
    private readonly Lock synthesis = new();   // una frase alla volta; la voce vecchia si chiude solo fra due frasi
    private Espeak? espeak;
    private bool espeakFailed;
    private string voice = "";
    private Task<PiperVoice?> loading = Task.FromResult<PiperVoice?>(null);
    private CancellationTokenSource speaking = new();

    /// <param name="voicesDir">Cartella con i file .onnx e .onnx.json delle voci.</param>
    /// <param name="espeakDataDir">Cartella espeak-ng-data.</param>
    public PiperSpeech(string voicesDir, string espeakDataDir, IAudioOutput output)
    {
        this.voicesDir = voicesDir;
        this.espeakDataDir = espeakDataDir;
        this.output = output;
        Voices = Catalog
            .Select(v => new VoiceInfo(v.Id, v.Name, File.Exists(ModelPath(v.File)) && File.Exists(ModelPath(v.File) + ".json"), v.Language))
            .ToList();
    }

    public IReadOnlyList<VoiceInfo> Voices { get; }

    public float Speed { get; set; } = 1f;

    public float Volume { get; set; } = 1f;

    public string Voice
    {
        get => voice;
        set
        {
            lock (gate)
            {
                if (value == voice) return;
                voice = value;
                Stop();
                var previous = loading;
                var file = Catalog.FirstOrDefault(v => v.Id == value).File;
                loading = file == null || !Voices.First(v => v.Id == value).Available
                    ? Task.FromResult<PiperVoice?>(null)
                    : Task.Run(() => Load(file));
                // La voce di prima si chiude quando non serve più (mai a metà di una frase).
                previous.ContinueWith(t =>
                {
                    lock (synthesis) t.Result?.Dispose();
                }, TaskScheduler.Default);
            }
        }
    }

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Task<PiperVoice?> voiceTask;
        CancellationToken token;
        lock (gate)
        {
            Stop();
            voiceTask = loading;
            token = speaking.Token;
        }

        float speed = Speed, volume = Volume;
        _ = Task.Run(async () =>
        {
            try
            {
                var piper = await voiceTask.ConfigureAwait(false);   // se si sta ancora caricando, aspetta
                if (piper == null) return;
                foreach (var phonemes in piper.Phonemize(TextNormalizer.Normalize(piper.EspeakVoice, text)))
                {
                    if (token.IsCancellationRequested) return;
                    float[] audio;
                    lock (synthesis)
                    {
                        if (token.IsCancellationRequested) return;
                        audio = piper.IdsToAudio(piper.PhonemesToIds(phonemes), piper.LengthScale / speed, volume);
                    }
                    if (token.IsCancellationRequested) return;
                    output.Enqueue(audio, piper.SampleRate);
                }
            }
            catch (Exception e)
            {
                Debug.WriteLine($"MonKey: sintesi non riuscita: {e}");   // la voce non deve mai bloccare la tastiera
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
        try
        {
            lock (synthesis) loading.Wait(TimeSpan.FromSeconds(5));
            if (loading.IsCompletedSuccessfully) loading.Result?.Dispose();
        }
        catch (AggregateException) { }
    }

    private string ModelPath(string file) => Path.Combine(voicesDir, file + ".onnx");

    private PiperVoice? Load(string file)
    {
        try
        {
            var sw = Stopwatch.StartNew();
            Espeak? e;
            lock (gate)
            {
                if (espeak == null && !espeakFailed)
                {
                    try { espeak = new Espeak(espeakDataDir); }
                    catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
                    {
                        espeakFailed = true;
                        Debug.WriteLine($"MonKey: espeak-ng non disponibile: {ex.Message}");
                    }
                }
                e = espeak;
            }
            if (e == null) return null;
            var piper = new PiperVoice(ModelPath(file), e);
            Debug.WriteLine($"MonKey: voce {file} caricata in {sw.ElapsedMilliseconds} ms");
            return piper;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"MonKey: voce {file} non caricata: {ex}");
            return null;
        }
    }
}
