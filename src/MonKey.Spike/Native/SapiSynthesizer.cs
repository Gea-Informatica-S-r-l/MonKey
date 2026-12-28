using System.Diagnostics;
using MonKey.Spike.Speech;

namespace MonKey.Spike.Native;

/// <summary>
/// Voci di Windows con SAPI 5, il motore vocale incluso in Windows, via COM: nessun pacchetto da scaricare.
/// Si usano le voci "OneCore" (le più recenti, quelle dell'Assistente vocale, es. Cosimo ed Elsa), che SAPI
/// trova solo se gli si indica la loro chiave di registro; se non ce ne sono nella lingua, le voci SAPI classiche.
/// </summary>
/// <remarks>
/// Gli oggetti COM si creano a ogni sintesi, sul thread che la chiede: costano pochi millisecondi
/// ed evitano di condividerli fra thread. L'audio va in memoria (22 kHz, 16 bit, mono) e poi
/// all'uscita audio di MonKey, così volume, velocità e interruzione funzionano come con Piper.
/// </remarks>
internal sealed class SapiSynthesizer : ISystemSynthesizer
{
    private const string OneCoreVoices = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices";
    private const string ClassicVoices = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices";
    private const int Format22kHz16BitMono = 22;   // SpeechAudioFormatType.SAFT22kHz16BitMono
    private const int SampleRate = 22050;
    private const int SpeakDefault = 0;            // sincrono

    /// <param name="languages">Codici SAPI delle lingue in esadecimale (italiano: 410; inglese: 409 USA, 809 Regno Unito).</param>
    public SapiSynthesizer(params string[] languages)
    {
        var voices = new List<(string, string)>();
        try
        {
            foreach (var category in new[] { OneCoreVoices, ClassicVoices })
            {
                foreach (var language in languages)
                foreach (dynamic token in Tokens(category, language))
                    voices.Add(((string)token.Id, ShortName(token.GetDescription())));
                if (voices.Count > 0) break;   // le classiche solo se mancano le OneCore
            }
        }
        catch (Exception e)
        {
            Debug.WriteLine($"MonKey: voci di Windows non disponibili: {e.Message}");
        }
        Voices = voices;
    }

    public IReadOnlyList<(string Id, string Name)> Voices { get; }

    public float[] Synthesize(string voiceId, string text, float speed, out int sampleRate)
    {
        sampleRate = SampleRate;
        // L'identificativo è la chiave di registro della voce: la sua categoria è la parte prima di \Tokens\.
        int tokens = voiceId.IndexOf(@"\Tokens\", StringComparison.OrdinalIgnoreCase);
        if (tokens < 0) return [];
        dynamic? token = null;
        foreach (dynamic t in Tokens(voiceId[..tokens], null))
            if (string.Equals((string)t.Id, voiceId, StringComparison.OrdinalIgnoreCase)) token = t;
        if (token == null) return [];

        dynamic voice = Create("SAPI.SpVoice");
        dynamic stream = Create("SAPI.SpMemoryStream");
        dynamic format = Create("SAPI.SpAudioFormat");
        format.Type = Format22kHz16BitMono;
        stream.Format = format;
        voice.Voice = token;
        voice.AudioOutputStream = stream;
        // Velocità SAPI da -10 a 10: +10 è circa tre volte più veloce, quindi un gradino vale 3^(1/10).
        voice.Rate = Math.Clamp((int)Math.Round(10 * Math.Log(speed) / Math.Log(3)), -10, 10);
        voice.Speak(text, SpeakDefault);

        byte[] bytes = (byte[])stream.GetData();
        var samples = new float[bytes.Length / 2];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = BitConverter.ToInt16(bytes, i * 2) / 32768f;
        return samples;
    }

    private static IEnumerable<object> Tokens(string category, string? language)
    {
        dynamic tokenCategory = Create("SAPI.SpObjectTokenCategory");
        tokenCategory.SetId(category, false);
        dynamic tokens = language == null ? tokenCategory.EnumerateTokens() : tokenCategory.EnumerateTokens($"Language={language}");
        for (int i = 0; i < tokens.Count; i++)
            yield return tokens.Item(i);
    }

    private static dynamic Create(string progId)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("SAPI esiste solo su Windows");
        return Activator.CreateInstance(Type.GetTypeFromProgID(progId, throwOnError: true)!)!;
    }

    /// <summary>"Microsoft Cosimo - Italian (Italy)" → "Cosimo"; "Microsoft Elsa Desktop - ..." → "Elsa Desktop".</summary>
    private static string ShortName(string description)
    {
        var name = description.Split(" - ")[0];
        return name.StartsWith("Microsoft ", StringComparison.Ordinal) ? name["Microsoft ".Length..] : name;
    }
}
