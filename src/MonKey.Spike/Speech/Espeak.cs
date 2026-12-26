using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MonKey.Spike.Speech;

/// <summary>
/// Fonemi IPA da espeak-ng, come piper-tts 1.9.2 (phonemize_espeak.py + espeakbridge.c, GPL-3.0).
/// espeak-ng ha uno stato globale: un solo Espeak per processo, chiamate serializzate.
/// </summary>
/// <remarks>
/// Serve una libreria espeak-ng con <c>espeak_TextToPhonemesWithTerminator</c>, che la versione ufficiale 1.52.0
/// non ha: si compila lo stesso commit di Piper con <c>tools/Build-EspeakNg.ps1</c>. Il nome "espeak-ng" vale
/// per espeak-ng.dll su Windows e libespeak-ng.dylib su macOS. Con dati in un percorso con lettere accentate
/// espeak-ng su Windows non li trova (Piper ha una correzione apposta): MonKey li tiene accanto all'eseguibile.
/// </remarks>
internal sealed partial class Espeak
{
    private const string Lib = "espeak-ng";

    private const int AudioOutputSynchronous = 2;
    private const int CharsAuto = 0;
    private const int PhonemesIpa = 0x02;

    private const int IntonationFullStop = 0x00000000;
    private const int IntonationComma = 0x00001000;
    private const int IntonationQuestion = 0x00002000;
    private const int IntonationExclamation = 0x00003000;
    private const int TypeClause = 0x00040000;
    private const int TypeSentence = 0x00080000;

    private const int ClausePeriod = 40 | IntonationFullStop | TypeSentence;
    private const int ClauseComma = 20 | IntonationComma | TypeClause;
    private const int ClauseQuestion = 40 | IntonationQuestion | TypeSentence;
    private const int ClauseExclamation = 45 | IntonationExclamation | TypeSentence;
    private const int ClauseColon = 30 | IntonationFullStop | TypeClause;
    private const int ClauseSemicolon = 30 | IntonationComma | TypeClause;

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int espeak_Initialize(int output, int buflength, string path, int options);

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int espeak_SetVoiceByName(string name);

    [LibraryImport(Lib)]
    private static unsafe partial byte* espeak_TextToPhonemesWithTerminator(
        byte** textPtr, int textMode, int phonemeMode, int* terminator);

    [GeneratedRegex(@"\([^)]+\)")]
    private static partial Regex LanguageSwitch();

    private readonly Lock gate = new();
    private string? currentVoice;

    public Espeak(string dataDir)
    {
        if (espeak_Initialize(AudioOutputSynchronous, 0, dataDir, 0) < 0)
            throw new InvalidOperationException("espeak-ng non si inizializza: " + dataDir);
    }

    /// <summary>Testo → fonemi, una lista per frase. Ogni fonema è un code point (dopo NFD).</summary>
    public List<List<string>> Phonemize(string voice, string text, IReadOnlySet<string>? vowelClusters = null)
    {
        var all = new List<List<string>>();
        var sentence = new List<string>();

        lock (gate)
        {
            if (currentVoice != voice)
            {
                if (espeak_SetVoiceByName(voice) != 0)
                    throw new InvalidOperationException("Voce espeak-ng sconosciuta: " + voice);
                currentVoice = voice;
            }

            foreach (var (phonemes, terminator, endOfSentence) in Clauses(text))
            {
                var p = LanguageSwitch().Replace(phonemes, "") + terminator;
                if (!endOfSentence)
                    p += " ";

                foreach (var rune in p.Normalize(NormalizationForm.FormD).EnumerateRunes())
                    sentence.Add(rune.ToString());

                if (endOfSentence)
                {
                    all.Add(MergeClusters(sentence, vowelClusters));
                    sentence = [];
                }
            }
        }

        if (sentence.Count > 0)
            all.Add(MergeClusters(sentence, vowelClusters));

        return all;
    }

    private static unsafe List<(string Phonemes, string Terminator, bool EndOfSentence)> Clauses(string text)
    {
        var result = new List<(string, string, bool)>();
        byte[] utf8 = Encoding.UTF8.GetBytes(text + "\0");

        fixed (byte* start = utf8)
        {
            byte* cursor = start;
            while (cursor != null)
            {
                int terminator = 0;
                byte* phonemes = espeak_TextToPhonemesWithTerminator(&cursor, CharsAuto, PhonemesIpa, &terminator);
                terminator &= 0x000FFFFF;

                string mark = terminator switch
                {
                    ClausePeriod => ".",
                    ClauseQuestion => "?",
                    ClauseExclamation => "!",
                    ClauseComma => ",",
                    ClauseColon => ":",
                    ClauseSemicolon => ";",
                    _ => "",
                };

                string ipa = phonemes == null ? "" : Marshal.PtrToStringUTF8((nint)phonemes) ?? "";
                result.Add((ipa, mark, (terminator & TypeSentence) == TypeSentence));
            }
        }

        return result;
    }

    private static List<string> MergeClusters(List<string> phones, IReadOnlySet<string>? clusters)
    {
        if (clusters is not { Count: > 0 })
            return phones;

        int maxLen = clusters.Max(c => c.EnumerateRunes().Count());
        var output = new List<string>();
        int i = 0;
        while (i < phones.Count)
        {
            string? match = null;
            int matchLen = 0;
            for (int n = Math.Min(maxLen, phones.Count - i); n > 1; n--)
            {
                string candidate = string.Concat(phones.Skip(i).Take(n));
                if (clusters.Contains(candidate))
                {
                    match = candidate;
                    matchLen = n;
                    break;
                }
            }

            if (match != null)
            {
                output.Add(match);
                i += matchLen;
            }
            else
            {
                output.Add(phones[i]);
                i++;
            }
        }

        return output;
    }
}
