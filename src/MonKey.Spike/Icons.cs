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
    public const string Sync = "\uE895";        // due frecce ad anello: c'è un aggiornamento
    public const string System = "\uE770";      // computer con ingranaggio: scheda sistema delle opzioni
    public const string Download = "\uE896";    // freccia giù: aggiorna
    public const string Search = "\uE721";      // lente: cerca un aggiornamento
    public const string Locale = "\uE775";      // A e carattere cinese: lingua dell'interfaccia (scheda sistema)
    public const string Language = "\uE8C1";    // caratteri di due alfabeti: la voce segue la lingua di scrittura
    public const string Zoom = "\uE71E";        // lente col +: la lente della tastiera (scheda tastiera)
    public const string Shield = "\uEA18";      // scudo: controllo del setup scaricato
    public const string Warning = "\uE7BA";     // triangolo: non riuscito, riprova
    public const string Tag = "\uE8EC";         // etichetta: versione
    public const string Globe = "\uE909";       // mondo: controllo automatico su internet
    public const string Forward = "\uE72A";     // freccia a destra
    public const string Clock = "\uE823";       // orologio: tempo della pressione prolungata (scheda tastiera)
    public const string Touch = "\uE7C9";       // mano che tocca: tempo di stabilità della lente (scheda tastiera)
    public const string Lock = "\uE72E";        // lucchetto: campo password, niente suggerimenti
    public const string Mouse = "\uE962";       // mouse: la pressione prolungata su ⇄ apre il touchpad
}
