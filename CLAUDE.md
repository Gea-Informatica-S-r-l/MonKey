# CLAUDE.md — MonKey

## Cos'è

MonKey è una **tastiera virtuale per schermo touch pensata per persone con difficoltà motorie**. Ha tasti molto grandi per ridurre gli errori di digitazione.

Scenario d'uso di riferimento:

- uno **schermo touch da 16" (16:9) dedicato interamente alla tastiera**;
- le applicazioni stanno su un **secondo schermo**;
- MonKey invia tasti, combinazioni e movimenti del puntatore all'applicazione che ha il fuoco, senza mai prenderlo.

La tastiera di sistema (tastiera a schermo di Windows, Tastiera Accessibilità di macOS) non è adatta a questo scenario: MonKey nasce per sostituirla.

Requisiti funzionali di base:

- inviare tasti, tasti speciali e combinazioni a qualsiasi applicazione visibile;
- controllare il puntatore come un touchpad;
- sistemi operativi: **Windows** (primo obiettivo) e **macOS** (dopo; c'è un Mac per le prove).

## Stato

Il progetto è un **prototipo** (`MonKey.Spike`) che verifica i punti tecnici rischiosi su Windows e il layout dei tasti. Funziona ed è stato provato sul touch reale per:

- finestra senza fuoco;
- invio di tasti e combinazioni;
- cursore virtuale col touchpad.

Non è ancora l'app definitiva: niente installazione, niente firma, niente macOS.

## Come lavoriamo

- **A piccoli passi**, ragionando su ogni aspetto tecnico e di esperienza d'uso prima di scrivere codice.
- **Prima il mockup, poi il codice**: ogni cambio di layout si disegna e si concorda prima di implementarlo.
- Le prove al tocco le fa l'utente sullo schermo vero. Claude compila e controlla che l'app parta, ma non può toccare lo schermo: un comportamento al tocco non è verificato finché l'utente non lo conferma.
- **Il prototipo spesso è aperto mentre si lavora** e blocca l'eseguibile. Prima di compilare controlla con `Get-Process MonKey.Spike`: se gira, compila in una cartella separata (`-o $env:TEMP\MonKeyCheck`) e **non chiuderlo**; è dell'utente.
- Commit solo su richiesta. Il repository è solo locale (ramo `main`, nessun remoto).

## Build ed esecuzione

```powershell
dotnet build C:\Git\MonKey\src\MonKey.Spike
dotnet run --project C:\Git\MonKey\src\MonKey.Spike          # tastiera sul primo schermo non principale
dotnet run --project C:\Git\MonKey\src\MonKey.Spike -- 1     # indice dello schermo esplicito
```

Il touch va associato allo schermo giusto in Windows: Pannello di controllo > Impostazioni Tablet PC > Configura.

## Stack

- **.NET 10**, C#, solution `MonKey.slnx`.
- **Avalonia 12.2.2** con FluentTheme, tema scuro, interfaccia costruita **in codice** (niente XAML).
- Interazione col sistema tramite **P/Invoke Win32** (`user32`, `comctl32`, `kernel32`, `advapi32`).

Avalonia è stato scelto per avere una sola interfaccia su Windows e macOS. La parte che parla col sistema operativo va tenuta isolata per piattaforma, così su macOS si aggiungerà un'implementazione accanto a quella Windows (`CGEvent`, `NSPanel` non attivante, permesso di Accessibilità).

Differenze di Avalonia 12 già incontrate:

- `SystemDecorations` è obsoleto, si usa `WindowDecorations`;
- `Path` è ambiguo con `System.IO.Path`: va scritto `Avalonia.Controls.Shapes.Path`.

## Architettura (`src/MonKey.Spike/`)

| File | Responsabilità |
|---|---|
| `Program.cs` | Avvio Avalonia, `App`, argomento opzionale con l'indice dello schermo |
| `KeyboardWindow.cs` | Finestra principale: a tutto schermo sul monitor touch, mai attiva; riga di stato (diagnostica e pulsante Chiudi); crea touchpad e tastiera |
| `Keyboard/KeyboardState.cs` | Stato: pagina visibile, variante Symbol, modificatori (`Off`/`Once`/`Locked`), Fn; evento `Changed` |
| `Keyboard/KeyboardController.cs` | Cosa fa ogni tasto: applica i modificatori, invia, aggiorna lo stato; clic del mouse sulla punta del cursore virtuale |
| `Keyboard/KeyboardLayouts.cs` | Le pagine come elenchi dichiarativi di `KeyDef` (riga, colonna, larghezza, etichetta, azione, stile). **Per spostare un tasto si cambia qui** |
| `Keyboard/KeyboardView.cs` | Griglia 8 × 4 che ridisegna la pagina a ogni cambio di stato (dopo il click, via `Dispatcher.Post`); nella pagina touchpad mette il touchpad sulle colonne 1–7. Segue il dito: evidenziazione, scivolamento, digitazione al rilascio, pressione prolungata con riempimento |
| `TouchpadArea.cs` | Area touchpad: 1 dito sposta, tocco = clic, 2 dita scorrono, tocco a 2 dita = clic destro. Ignora il mouse |
| `CursorOverlay.cs` | Il cursore virtuale disegnato: freccia arancione in una finestrella trasparente, topmost, trasparente ai clic |
| `Input/VirtualCursor.cs` | Posizione del cursore virtuale, sempre fuori dallo schermo della tastiera |
| `Input/WindowsInputInjector.cs` | `SendInput`: testo Unicode, combinazioni di tasti virtuali (enum `Vk`), mouse, rotellina |
| `Native/Win32.cs` | Dichiarazioni P/Invoke |
| `Native/ForegroundInfo.cs` | Diagnostica: finestra attiva, elevazione del suo processo, posizione del cursore |

## Decisioni tecniche (e perché)

1. **La tastiera non prende mai il fuoco.** Lo fanno:
   - lo stile `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`;
   - un subclass della finestra che risponde `MA_NOACTIVATE` a `WM_MOUSEACTIVATE` e `PA_NOACTIVATE` a `WM_POINTERACTIVATE`.

   Tutti i pulsanti hanno `Focusable = false`.
2. **Il tocco non deve diventare mouse.** Avalonia riceve il tocco come `WM_POINTER*`; se un evento non risulta gestito lo passa a `DefWindowProc`, e Windows lo trasforma in mouse spostando il cursore sul 16".
   - La finestra registra handler di bubble con `handledEventsToo` che marcano gestito ogni evento non-mouse.
   - La riga di stato conta gli eventi mouse nati dal tocco (firma `0xFF515700` in `GetMessageExtraInfo`): deve restare a 0.
3. **Il touchpad guida un cursore virtuale, non il cursore di sistema.** Prima si inviavano movimenti relativi, ma durante il tocco il cursore di sistema finiva sotto il dito.
   - Ora il touchpad muove la freccia arancione, con coordinate assolute in pixel fisici, confinata fuori dallo schermo della tastiera.
   - Il cursore di sistema si porta sulla punta (`SetCursorPos`) **solo prima di un clic o della rotellina**.
   - La freccia parte al centro dello schermo delle applicazioni.
4. **Primo piano della freccia.** Tra finestre topmost vince l'ultima attivata (menu, tooltip, barra delle applicazioni). Il primo piano si riafferma con `SetWindowPos(HWND_TOPMOST)` in tre momenti:
   - a ogni movimento;
   - su `EVENT_SYSTEM_FOREGROUND` / `EVENT_SYSTEM_MENUPOPUPSTART` (`SetWinEventHook`);
   - ogni 250 ms.
5. **Testo come Unicode, scorciatoie come tasti virtuali.** Lettere, accentate, simboli ed emoticon partono con `KEYEVENTF_UNICODE`, indipendenti dal layout. Le combinazioni (Ctrl+C, frecce, F1–F12, ...) partono come tasti virtuali, con il flag esteso dove serve.
6. **I tasti partono al rilascio e si corregge scivolando.** Chi ha difficoltà motorie spesso appoggia la mano nel punto sbagliato. Per questo i tasti non sono `Button`: il dito lo segue `KeyboardView`, che cattura il puntatore e fa così:
   - alla pressione evidenzia il tasto sotto il dito, e l'evidenziazione lo segue mentre scivola;
   - al rilascio parte il tasto evidenziato;
   - negli spazi fra i tasti resta evidenziato l'ultimo;
   - se il dito esce dalla tastiera, l'evidenziazione si spegne e non parte niente (annullamento);
   - si segue un dito alla volta;
   - dopo una pressione prolungata il dito viene ignorato fino al rilascio, così non "tocca" il tasto che la nuova pagina gli mette sotto.
7. **Limite noto: UIPI.** Un processo normale non può inviare input alle app avviate come amministratore, né salire sopra il menu Start e altre interfacce di sistema. La soluzione è `uiAccess=true` nel manifest, con l'eseguibile firmato e installato in Program Files: da affrontare nel passaggio dal prototipo all'app vera. Le schermate UAC e di login restano comunque irraggiungibili.

## Layout della tastiera

La griglia è di **8 colonne × 4 file** a tutto schermo. Il tasto **⇄** sta sempre in fondo a destra:

- **tocco**: dalle lettere apre le funzioni; dalle funzioni, dai simboli e dal touchpad riporta alle lettere;
- **pressione prolungata** (500 ms, il tasto si riempie dal basso mentre lo tieni): apre il touchpad. Staccando prima vale come tocco.

**Pagina 1, lettere**:

- alfabeto in ordine A–Z, 8 per fila (i tasti sono circa 44 × 49 mm su un 16");
- ultima fila: `Y Z Del ␣(2) ⌫ ↵ ⇄`;
- le lettere sono minuscole e diventano maiuscole sui tasti quando Caps è attivo.

**Touchpad** (pressione prolungata su ⇄): occupa le colonne 1–7. Ultima colonna, dall'alto: `Right click`, `Left click`, un posto **libero apposta** che separa i clic da ⇄, poi ⇄. I clic partono sulla punta del cursore virtuale.

**Pagina 2, funzioni** (32 tasti singoli, come le altre pagine):

```
Esc  | PrtSc | Del | Fn     | 1 | 2 | 3 | Symbol
Tab  | Win   | Alt | Alt Gr | 4 | 5 | 6 | ⌫
Caps | Home  | ↑   | End    | 7 | 8 | 9 | ↵
Ctrl | ←     | ↓   | →      | * | 0 | # | ⇄
```

- colonne 1–4 disposte come su un PC: prima colonna Esc, Tab, Caps, Ctrl; frecce a T rovesciata in basso, Home ed End ai lati di ↑;
- colonne 5–7: lo stesso tastierino della pagina Symbol, nella stessa posizione; con un modificatore attivo le cifre partono come combinazione (Ctrl, poi 1 = Ctrl+1);
- colonna 8 fissa: Symbol, ⌫, ↵, ⇄.

- **Caps, Ctrl, Alt e Alt Gr sono agganciati**, perché chi ha difficoltà motorie non può tenere premuti due tasti insieme:
  - primo tocco: attivi per il tasto successivo (blu), e la tastiera torna alle lettere;
  - secondo tocco: bloccati (arancione), e la tastiera torna alle lettere;
  - terzo tocco: spenti.
- Caps vale come Shift nelle combinazioni (Caps + freccia seleziona).
- Alt Gr si invia come Alt destro (`VK_RMENU`).
- **Fn** trasforma il tastierino in F1–F12 e Home/End in PgUp/PgDn. Resta evidenziato (blu) finché è attivo; un secondo tocco lo spegne, e si spegne da solo dopo un tasto F.

**Pagina 3, Symbol**, in 4 varianti scelte col tasto in alto a destra (`1/4` … `4/4`):

- colonne 1–4: 16 simboli che cambiano con la variante:
  - 1/4 scrittura comune;
  - 2/4 trattini, barre, parentesi e operatori;
  - 3/4 ``$ £ ° § | ~ ^ ` ç``, con **7 posti lasciati liberi apposta**;
- colonne 5–7: tastierino telefonico fisso, `123 / 456 / 789 / *0#`;
- colonna 8, fissa: variante, ⌫, ␣, ⇄;
- 4/4: 28 emoticon sulle colonne 1–7, senza tastierino;
- la pagina resta aperta finché non si tocca ⇄.

## Convenzioni

- **UI, commenti e documentazione in italiano**; nomi di tipi, metodi e variabili in inglese (PascalCase per tipi e membri pubblici, camelCase per locali e campi privati).
- **Etichette dei tasti: terminologia inglese** (`Del`, `PrtSc`, `PgUp`, ...) e simboli dove esistono (`␣` per lo spazio, `⌫`, `↵`, `⇄`), mai parole italiane come "spazio".
- Un file per responsabilità: la finestra orchestra, `Keyboard/` contiene stato, azioni, layout e vista, `Input/` e `Native/` contengono la parte di sistema operativo. **Niente Win32 dentro i layout o la vista.**
- Le costanti di comportamento (guadagno del touchpad, soglie del tocco, dimensioni dei caratteri) stanno in cima al file che le usa, con un commento.
- File in UTF-8; in repository fine riga normalizzata da `.gitattributes`.

## Da verificare / prossimi passi

- Prove al tocco della versione a tre pagine:
  - emoticon disegnate a colori sui tasti e arrivo in Word, nel browser e in WhatsApp;
  - Alt Gr + E = € sul layout italiano;
  - comportamento di PrtSc;
  - durata della pressione prolungata su ⇄ (500 ms) e leggibilità del riempimento;
  - digitazione al rilascio con correzione scivolando: visibilità dell'evidenziazione e comodità dell'annullamento uscendo dalla tastiera.
- Rischio d'uso: ⌫ e ↵ sono adiacenti e ↵ è largo una lettera. Se gli errori sono frequenti si valutano un distacco o una pressione prolungata su Invio.
- Passaggio all'app vera: `uiAccess`, firma, installazione, avvio automatico.
- Porting macOS: implementazioni di invio input e di finestra non attivante dietro interfacce comuni.
