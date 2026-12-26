using Avalonia.Media;

namespace MonKey.Spike;

/// <summary>
/// Icone dei comandi di MonKey (niente parole sui comandi, così l'app si può tradurre).
/// Sono i glifi monocromatici del carattere di icone di Windows: Segoe Fluent Icons su Windows 11,
/// Segoe MDL2 Assets su Windows 10, con gli stessi codici. Su macOS servirà un'altra fonte (SF Symbols o disegni).
/// </summary>
internal static class Icons
{
    public static readonly FontFamily Font = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public const string Settings = "\uE713";    // ingranaggio
    public const string Close = "\uE711";       // ✕
    public const string Check = "\uE73E";       // ✓
    public const string Add = "\uE710";         // +
    public const string Remove = "\uE738";      // −
    public const string Volume = "\uE767";      // altoparlante
    public const string Message = "\uE8BD";     // fumetto
    public const string Keyboard = "\uE765";    // tastiera
    public const string Info = "\uE946";        // i in un cerchio
    public const string Contact = "\uE77B";     // persona
    public const string Speed = "\uEC4A";       // tachimetro
    public const string Play = "\uE768";        // ▶
    public const string Edit = "\uE70F";        // matita
    public const string Stop = "\uE71A";        // ■
    public const string Folder = "\uE8B7";      // cartella (gruppo di frasi)
    public const string Computer = "\uE7F4";   // voci del sistema operativo
    public const string Delete = "\uE74D";      // cestino
    public const string Up = "\uE74A";          // freccia su
    public const string Down = "\uE74B";        // freccia giù
    public const string Refresh = "\uE72C";     // frecce in cerchio: rifà il primo avvio
}
