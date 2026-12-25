namespace MonKey.Spike.Prediction;

/// <summary>
/// Predizione delle parole: completa la parola in corso o propone la successiva.
/// Dietro un'interfaccia per poterla sostituire più avanti (per esempio con un piccolo modello ONNX).
/// </summary>
/// <remarks>Le parole sono sempre in minuscolo; maiuscole e prefisso digitato li gestisce chi chiama.</remarks>
internal interface IWordPredictor
{
    /// <summary>
    /// Fino a <paramref name="count"/> parole che iniziano con <paramref name="prefix"/>
    /// (vuoto = parola successiva), in ordine di probabilità.
    /// </summary>
    /// <param name="previous">Le parole precedenti della frase, la più recente per ultima.</param>
    IReadOnlyList<string> Suggest(IReadOnlyList<string> previous, string prefix, int count);

    /// <summary>L'utente ha scritto <paramref name="word"/> dopo <paramref name="previous"/>.</summary>
    void Learn(IReadOnlyList<string> previous, string word);

    /// <summary>Salva quanto appreso.</summary>
    void Save();
}
