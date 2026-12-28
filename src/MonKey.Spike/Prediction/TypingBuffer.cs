using System.Text;

namespace MonKey.Spike.Prediction;

/// <summary>
/// Ciò che MonKey ha scritto dall'ultimo azzeramento. MonKey non vede il testo dell'applicazione
/// di destinazione: la predizione lavora solo su questo buffer, che va azzerato quando il cursore
/// di testo potrebbe essersi spostato (Invio, frecce, clic, cambio di finestra attiva).
/// </summary>
internal sealed class TypingBuffer
{
    private const int MaxLength = 200;   // basta per le ultime parole della frase
    private readonly StringBuilder text = new();
    private readonly IWordPredictor predictor;

    public TypingBuffer(IWordPredictor predictor) => this.predictor = predictor;

    /// <summary>Il buffer è cambiato: i suggerimenti vanno ricalcolati.</summary>
    public event Action? Changed;

    /// <summary>
    /// Vero in un campo password: non si tiene, non si impara e non si suggerisce niente. Cambiando si riparte da zero,
    /// senza imparare la parola in corso. Non avvisa con <see cref="Changed"/>: lo fa chi lo cambia.
    /// </summary>
    public bool Suspended
    {
        get => suspended;
        set
        {
            if (suspended == value) return;
            suspended = value;
            text.Clear();
        }
    }

    private bool suspended;

    /// <summary>La parola in corso, così come è stata digitata (maiuscole comprese).</summary>
    public string CurrentWord
    {
        get
        {
            int start = text.Length;
            while (start > 0 && IsWordChar(text[start - 1])) start--;
            return text.ToString(start, text.Length - start);
        }
    }

    /// <summary>
    /// Vero se ha senso proporre parole: dentro una parola, oppure dopo uno spazio o a buffer vuoto.
    /// Subito dopo un segno (es. "casa,") no: il suggerimento finirebbe attaccato al segno.
    /// </summary>
    public bool CanSuggest => !suspended && (text.Length == 0 || IsWordChar(text[^1]) || text[^1] == ' ');

    /// <summary>Le parole complete della frase in corso, la più recente per ultima.</summary>
    public IReadOnlyList<string> PreviousWords
    {
        get
        {
            var all = text.ToString();
            int end = all.Length - CurrentWord.Length;
            if (end == 0) return [];
            // La frase in corso inizia dopo l'ultimo . ! ? (o un a capo).
            int start = all.LastIndexOfAny(SentenceEnd, end - 1) + 1;
            if (end <= start) return [];
            return SplitWords(all[start..end]);
        }
    }

    /// <summary>Testo inviato all'applicazione. Una parola finita viene appresa.</summary>
    public void Type(string typed)
    {
        if (suspended) return;
        foreach (var c in typed)
        {
            if (!IsWordChar(c))
            {
                var word = CurrentWord;
                if (word.Length > 0) predictor.Learn(PreviousWords, word);
            }
            text.Append(c);
        }
        if (text.Length > MaxLength) text.Remove(0, text.Length - MaxLength);
        Changed?.Invoke();
    }

    public void Backspace()
    {
        if (text.Length > 0) text.Length--;
        Changed?.Invoke();
    }

    /// <summary>Il testo è lo stesso ma i suggerimenti vanno ricalcolati (cambio della lingua di scrittura).</summary>
    public void Refresh() => Changed?.Invoke();

    /// <summary>Il cursore di testo potrebbe essersi spostato: si riparte da zero.</summary>
    public void Reset()
    {
        if (text.Length == 0) return;
        text.Clear();
        Changed?.Invoke();
    }

    private static readonly char[] SentenceEnd = ['.', '!', '?', '\n'];

    private static bool IsWordChar(char c) => char.IsLetter(c);

    private static List<string> SplitWords(string s)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        foreach (var c in s)
        {
            if (IsWordChar(c)) { word.Append(c); continue; }
            if (word.Length > 0) { words.Add(word.ToString()); word.Clear(); }
        }
        if (word.Length > 0) words.Add(word.ToString());
        return words;
    }
}
