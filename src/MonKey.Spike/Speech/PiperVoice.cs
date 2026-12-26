using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace MonKey.Spike.Speech;

/// <summary>
/// Una voce Piper (modello VITS in ONNX + configurazione JSON), come piper-tts 1.9.2 voice.py (GPL-3.0).
/// Verificata: stessi id dei fonemi di Piper in Python su 40 frasi italiane, per Serena e Riccardo.
/// </summary>
internal sealed class PiperVoice : IDisposable
{
    private const string Bos = "^";
    private const string Eos = "$";
    private const string Pad = "_";

    private readonly InferenceSession session;
    private readonly Espeak espeak;
    private readonly Dictionary<string, int[]> idMap;
    private readonly HashSet<string>? vowelClusters;
    private readonly bool multiSpeaker;

    public string EspeakVoice { get; }
    public int SampleRate { get; }
    public float NoiseScale { get; }
    public float LengthScale { get; }
    public float NoiseW { get; }

    public PiperVoice(string onnxPath, Espeak espeak)
    {
        this.espeak = espeak;

        using var json = JsonDocument.Parse(File.ReadAllText(onnxPath + ".json"));
        var root = json.RootElement;

        string type = root.TryGetProperty("phoneme_type", out var t) ? t.GetString() ?? "espeak" : "espeak";
        if (type != "espeak")
            throw new NotSupportedException("Solo voci espeak: " + type);

        EspeakVoice = root.GetProperty("espeak").GetProperty("voice").GetString()!;
        SampleRate = root.GetProperty("audio").GetProperty("sample_rate").GetInt32();
        var inference = root.GetProperty("inference");
        NoiseScale = inference.GetProperty("noise_scale").GetSingle();
        LengthScale = inference.GetProperty("length_scale").GetSingle();
        NoiseW = inference.GetProperty("noise_w").GetSingle();
        multiSpeaker = root.TryGetProperty("num_speakers", out var ns) && ns.GetInt32() > 1;

        idMap = [];
        foreach (var entry in root.GetProperty("phoneme_id_map").EnumerateObject())
            idMap[entry.Name] = entry.Value.EnumerateArray().Select(v => v.GetInt32()).ToArray();

        if (root.TryGetProperty("vowel_clusters", out var vc) && vc.ValueKind == JsonValueKind.Array)
            vowelClusters = vc.EnumerateArray()
                .Select(c => c.ValueKind == JsonValueKind.Array
                    ? string.Concat(c.EnumerateArray().Select(x => x.GetString()))
                    : c.GetString()!)
                .ToHashSet();

        session = new InferenceSession(onnxPath);
    }

    public List<List<string>> Phonemize(string text) => espeak.Phonemize(EspeakVoice, text, vowelClusters);

    public List<long> PhonemesToIds(List<string> phonemes)
    {
        var ids = new List<long>();
        ids.AddRange(idMap[Bos].Select(i => (long)i));
        ids.AddRange(idMap[Pad].Select(i => (long)i));
        foreach (var p in phonemes)
        {
            if (!idMap.TryGetValue(p, out var pid))
                continue;   // come Piper: fonema mancante, si salta
            ids.AddRange(pid.Select(i => (long)i));
            ids.AddRange(idMap[Pad].Select(i => (long)i));
        }
        ids.AddRange(idMap[Eos].Select(i => (long)i));
        return ids;
    }

    /// <summary>Un blocco audio float [-1, 1] per frase, normalizzato come Piper.</summary>
    /// <param name="speed">1 = normale; 1.25 = più veloce (length_scale diviso per la velocità).</param>
    public IEnumerable<float[]> Synthesize(string text, float speed = 1f, float volume = 1f)
    {
        foreach (var phonemes in Phonemize(text))
        {
            if (phonemes.Count == 0)
                continue;
            yield return IdsToAudio(PhonemesToIds(phonemes), LengthScale / speed, volume);
        }
    }

    public float[] IdsToAudio(List<long> ids, float lengthScale, float volume = 1f)
    {
        var input = new DenseTensor<long>(ids.ToArray(), [1, ids.Count]);
        var lengths = new DenseTensor<long>(new long[] { ids.Count }, [1]);
        var scales = new DenseTensor<float>(new[] { NoiseScale, lengthScale, NoiseW }, [3]);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input", input),
            NamedOnnxValue.CreateFromTensor("input_lengths", lengths),
            NamedOnnxValue.CreateFromTensor("scales", scales),
        };
        if (multiSpeaker)
            inputs.Add(NamedOnnxValue.CreateFromTensor("sid", new DenseTensor<long>(new long[] { 0 }, [1])));

        using var results = session.Run(inputs);
        float[] audio = results.First().AsEnumerable<float>().ToArray();

        float max = 0;
        foreach (float s in audio)
            max = Math.Max(max, Math.Abs(s));
        float gain = max < 1e-8f ? 0 : volume / max;
        for (int i = 0; i < audio.Length; i++)
            audio[i] = Math.Clamp(audio[i] * gain, -1f, 1f);

        return audio;
    }

    public void Dispose() => session.Dispose();
}
