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

Il progetto è un **prototipo** (`MonKey.Spike`, eseguibile `MonKey.exe`) che verifica i punti tecnici rischiosi su Windows e il layout dei tasti. Funziona ed è stato provato sul touch reale per:

- finestra senza fuoco;
- invio di tasti e combinazioni;
- cursore virtuale col touchpad.

Non è ancora l'app definitiva: c'è un setup per Windows (versione di prova, non firmata), niente firma, niente macOS.

## Come lavoriamo

- **A piccoli passi**, ragionando su ogni aspetto tecnico e di esperienza d'uso prima di scrivere codice.
- **Prima il mockup, poi il codice**: ogni cambio di layout si disegna e si concorda prima di implementarlo.
- Le prove al tocco le fa l'utente sullo schermo vero. Claude compila e controlla che l'app parta, ma non può toccare lo schermo: un comportamento al tocco non è verificato finché l'utente non lo conferma.
- **Il prototipo spesso è aperto mentre si lavora** e blocca l'eseguibile. Prima di compilare controlla con `Get-Process MonKey`: se gira, compila in una cartella separata (`-o $env:TEMP\MonKeyCheck`) e **non chiuderlo**; è dell'utente.
- Commit e push solo su richiesta. Il repository è pubblico su GitHub: https://github.com/Gea-Informatica-S-r-l/MonKey (ramo `main`, remoto `origin`). Licenza **GNU GPL-3.0** (`LICENSE`), deliberata da Gea Informatica S.r.l.; i testi delle licenze dei componenti, dei dati e delle voci stanno in `src/MonKey.Spike/Licenses/` (copiati accanto all'eseguibile, elenco in `Licenses/README.md`): un componente o un dato nuovo va aggiunto lì e nella pagina About.

## Build ed esecuzione

```powershell
dotnet build C:\Git\MonKey\src\MonKey.Spike
dotnet run --project C:\Git\MonKey\src\MonKey.Spike          # primo avvio guidato la prima volta, poi lo schermo scelto lì
dotnet run --project C:\Git\MonKey\src\MonKey.Spike -- 1     # indice dello schermo esplicito, niente primo avvio
```

La voce ha bisogno di file che non stanno in git (troppo grandi), in `third_party/` nella radice del repository; senza, MonKey funziona muto:

```powershell
pwsh C:\Git\MonKey\tools\Get-PiperVoices.ps1    # voci Serena, Riccardo, Cori e Joe (~320 MB), con controllo SHA-256
pwsh C:\Git\MonKey\tools\Build-EspeakNg.ps1     # espeak-ng compilato (serve Visual Studio con C++ e CMake)
```

Il touch va associato allo schermo giusto in Windows: Pannello di controllo > Impostazioni Tablet PC > Configura (è `MultiDigiMon.exe`).

### Setup per Windows

```powershell
pwsh C:\Git\MonKey\installer\Build-Setup.ps1                                   # versione di prova: non firmata, uiAccess=false
pwsh C:\Git\MonKey\installer\Build-Setup.ps1 -Sign -CertThumbprint <impronta>  # firmata, uiAccess=true
```

- Servono `third_party/` (voci ed espeak-ng) e Inno Setup 6.7 (`winget install JRSoftware.InnoSetup`, si installa per l'utente in `%LOCALAPPDATA%\Programs\Inno Setup 6`).
- Serve anche `third_party\vcredist\vc_redist.x64.exe` (`pwsh tools\Get-VcRedist.ps1`, da `aka.ms/vc14`, ~18 MB; si controllano firma di Microsoft e versione ≥ 14.40, con `tools\Test-VcRedist.ps1`). ONNX Runtime usa `MSVCP140*.dll` e `VCRUNTIME140*.dll` del sistema: su un PC senza runtime Visual C++ la voce Piper non parte (le voci di Windows sì). Il setup lo installa in silenzio solo se manca o è più vecchio della 14.40 (`VCRedistNeeded`, registro `HKLM\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64`). Niente copie delle DLL accanto all'eseguibile: quelle distribuibili di Visual Studio 2019 sono 14.29, e Windows userebbe quelle anche dove il sistema ne ha di più nuove.
- Pubblica con il profilo `Properties/PublishProfiles/win-x64.pubxml` (self-contained, niente trimming perché SAPI usa `dynamic`; fuori simboli nativi, `.lib` e Riccardo) in `publish\win-x64`, poi compila `installer\MonKey.iss` in `publish\setup\MonKey-Setup-<versione>.exe` (~142 MB). La versione sta nel `.csproj`.
- Setup in italiano o inglese (finestrella della lingua di Inno, proposta quella di Windows; aggiornando, quella di prima): è anche la lingua dell'interfaccia di MonKey (`HKLM\Software\MonKey\Language`, `it`/`en`). Licenza GPL-3.0 con "accetto": in italiano `installer/License.it.txt` (traduzione non ufficiale linkata da gnu.org, con l'avviso, seguita dal testo inglese; se manca, `LICENSE`). Controllo degli aggiornamenti (spuntato, `HKLM\Software\MonKey\CheckUpdates`), voci (Serena inclusa; Riccardo, Cori e Joe scaricati durante l'installazione con SHA-256, Cori spuntata nella prima installazione in inglese: URL e impronte vanno tenuti allineati con `tools/Get-PiperVoices.ps1`); testi del setup in `[Messages]` e `[CustomMessages]` per lingua, icona sul desktop, avvio all'accesso (non spuntato, chiave `Run` di HKLM). Cartella fissa in Program Files (requisito di `uiAccess`). Editore Gea Informatica S.r.l.; `AppId` da non cambiare mai. Disinstallando chiede se cancellare `%LOCALAPPDATA%\MonKey` (predefinito No).
- `uiAccess`: `app.manifest` (false) e `app.uiaccess.manifest` (true, scelto con `-p:UiAccess=true`) vanno tenuti uguali tranne quell'attributo. Con `uiAccess=true` un eseguibile non firmato o fuori da Program Files non parte (0x8007202B).
- Icona e immagini del setup si rigenerano da `img/Logo.png` con `installer\Make-Images.ps1`.

### Aggiornamenti (GitHub Releases)

- MonKey installato legge `releases/latest` del repository all'avvio (dopo 30 s) e ogni 24 ore, se il controllo è acceso (casella del setup, poi scheda sistema delle opzioni). Versione nuova → cerchio arancione con due frecce ad anello nell'angolo di ⚙ e della scheda sistema; un tocco sul tasto con la versione scarica `MonKey-Setup-<versione>.exe`, controlla l'impronta SHA-256 pubblicata da GitHub (`digest` dell'asset: senza, non installa) e lo avvia con `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /restart=1`. Windows chiede il permesso di amministratore (serve chi assiste); MonKey si chiude, il setup aggiorna con le scelte precedenti (Riccardo non si riscarica se c'è già) e lo riapre come l'utente di prima.
- Solo per MonKey installato dal setup (cartella = `InstallLocation` della chiave di disinstallazione di Inno); da una cartella di sviluppo la scheda sistema mostra gli aggiornamenti in grigio.
- Pubblicare una versione: alzare `<Version>` nel `.csproj`, commit e push su `main`, `Build-Setup.ps1`, poi `pwsh installer\Publish-Release.ps1 -Notes "..."` (serve GitHub CLI con `gh auth login`): crea il tag `v<versione>` e la release col setup, e verifica l'impronta. Pubblicata la release, gli utenti la vedono: è un'azione pubblica.
- Quando ci sarà il certificato: controllare anche la firma Authenticode del setup scaricato prima di avviarlo; compilazione delle release con GitHub Actions. Scartati Velopack/Squirrel: installano per utente in `%LOCALAPPDATA%`, incompatibile con `uiAccess`.

## Stack

- **.NET 10**, C#, solution `MonKey.slnx`.
- **Avalonia 12.2.2** con FluentTheme, tema scuro, interfaccia costruita **in codice** (niente XAML).
- Interazione col sistema tramite **P/Invoke Win32** (`user32`, `comctl32`, `kernel32`, `advapi32`, `winmm`).
- Voce: **Piper** in .NET con **ONNX Runtime 1.32** (NuGet `Microsoft.ML.OnnxRuntime`) ed **espeak-ng** compilato dallo stesso commit di Piper (P/Invoke).

Avalonia è stato scelto per avere una sola interfaccia su Windows e macOS. La parte che parla col sistema operativo va tenuta isolata per piattaforma, così su macOS si aggiungerà un'implementazione accanto a quella Windows (`CGEvent`, `NSPanel` non attivante, permesso di Accessibilità).

Differenze di Avalonia 12 già incontrate:

- `SystemDecorations` è obsoleto, si usa `WindowDecorations`;
- `Path` è ambiguo con `System.IO.Path`: va scritto `Avalonia.Controls.Shapes.Path`.

## Architettura (`src/MonKey.Spike/`)

| File | Responsabilità |
|---|---|
| `Program.cs` | Avvio Avalonia, `App`, argomento opzionale con l'indice dello schermo; senza argomento e con il primo avvio non finito parte `ScreenSetup`, poi la tastiera |
| `FirstRun/ScreenSetup.cs` | Primo avvio, passi 1–2, prima della tastiera: una `ScreenSetupWindow` per schermo (numerati da sinistra), scelta dello schermo (saltata con uno solo), prova del tocco (saltata senza digitalizzatori touch): MonKey vede su quale finestra arriva il tocco; se non è quella scelta, "Abbina il tocco" nasconde le pagine e apre `MultiDigiMon.exe -touch`. Alla fine salva lo schermo e apre la tastiera |
| `FirstRun/ScreenSetupWindow.cs` | Pagina a tutto schermo del primo avvio: numero grande e ✓ arancione; poi cerchio da toccare, Abbina il tocco, Salta. Nella prova del tocco tutte le finestre mostrano la stessa pagina, così i tasti si raggiungono anche col tocco non abbinato (Windows lo porta nella stessa posizione relativa sull'altro schermo). Testi delle spiegazioni in costanti in cima |
| `Localization/Strings.cs` | Testi dell'interfaccia per lingua (italiano, inglese): testi guida delle opzioni, primo avvio, conferma della chiusura, About con i crediti. Un'istanza per lingua con proprietà `required` (il compilatore segnala i testi mancanti); `Strings.Current` è la lingua dell'interfaccia, aggiornata da `Settings`. Lingua di Windows se non è installato dal setup; inglese se quella di Windows non c'è |
| `FirstRun/ReadyView.cs` | Primo avvio, passo 4, sopra la tastiera: "MonKey è pronto", ⚙ per cambiare le scelte, ✓ dove c'è ⇄; con ✓ il primo avvio è finito |
| `Update/UpdateChecker.cs` | Aggiornamenti da GitHub Releases: controllo (all'avvio dopo 30 s, ogni 24 h, o a richiesta), versione nuova, scaricamento in `%TEMP%\MonKey\updates` con avanzamento, controllo SHA-256 col `digest` pubblicato, avvio del setup; stati per la scheda sistema, `HasNews` per il segnale arancione, `SetupStarted` per chiudere MonKey. Niente dati dell'utente nelle richieste (User-Agent generico) |
| `Update/IInstallation.cs`, `Native/WindowsInstallation.cs` | L'installazione per piattaforma: se MonKey gira dalla cartella del setup (chiave di disinstallazione di Inno, stesso `AppId`), controllo scelto nel setup (`HKLM\Software\MonKey\CheckUpdates`), nome del setup nelle release, avvio del setup silenzioso (annullato se il permesso di amministratore è negato) |
| `Native/WindowsTouchSetup.cs` | C'è un touch (`SM_MAXIMUMTOUCHES`); `MultiDigiMon.exe -touch` (chiede sempre l'amministratore) atteso fino alla chiusura |
| `KeyboardWindow.cs` | Finestra principale: a tutto schermo sul monitor touch, mai attiva; ⚙ (opzioni) e ✕ (chiudi, rosso), metà colonna ciascuno, messi dalla vista nella barra in alto; apre opzioni e conferma della chiusura come pannelli sopra la tastiera; crea predizione, touchpad e tastiera; al primo avvio, al posto della splash, la scheda voce delle opzioni da sola (passo 3) e `ReadyView`; il tasto ↻ delle opzioni (scheda sistema) rifà il primo avvio facendo ripartire MonKey; crea gli aggiornamenti, mette il segnale arancione (frecce ad anello) su ⚙ quando ce n'è uno e si chiude quando parte il setup; azzera i suggerimenti a ogni clic e cambio di finestra attiva |
| `Keyboard/KeyboardState.cs` | Stato: pagina visibile, sottopagina 1/2-2/2 (simboli, emoticon, frasi), gruppo di frasi scelto, modalità voce, modificatori (`Off`/`Once`/`Locked`), Fn; evento `Changed` (lente e lingua stanno in `Settings`) |
| `Keyboard/KeyboardController.cs` | Cosa fa ogni tasto: applica i modificatori, invia, aggiorna lo stato e il buffer di scrittura; suggerimenti (con le maiuscole giuste) e loro accettazione; clic del mouse sulla punta del cursore virtuale |
| `Keyboard/KeyboardLayouts.cs` | Le pagine come elenchi dichiarativi di `KeyDef` (riga, colonna, larghezza, etichetta, azione, stile). **Per spostare un tasto si cambia qui** |
| `Keyboard/KeyboardView.cs` | Barra in alto (colonne 1–6 suggerimenti, 7 lingua, 8 ⚙ e ✕), mai ingrandita, alta quanto dice `Settings` (i caratteri della barra seguono l'altezza), sopra una finestra ritagliata con la griglia 8 × 4; ridisegna la pagina a ogni cambio di stato (dopo il click, via `Dispatcher.Post`); nella pagina touchpad mette il touchpad sulle colonne 1–7. Segue il dito: evidenziazione, scivolamento, digitazione al rilascio, pressione prolungata con riempimento. Lente: ingrandimento attorno al dito al primo contatto, tempo di stabilità su tutti i contatti della mano, scorrimento ai bordi, ✕ per annullare (costanti `Lens*` in cima al file) |
| `Phrases/PhraseBook.cs` | Frasi pronte a gruppi in `%LOCALAPPDATA%\MonKey\phrases.json` (JSON leggibile, accentate così come sono); al primo avvio 4 gruppi di partenza nella lingua dell'interfaccia (cambiando lingua diventano quelli della lingua nuova, solo se non sono stati toccati); un file rovinato non si sovrascrive; ultime 3 frasi dette, solo in memoria; evento `Changed` |
| `Prediction/IWordPredictor.cs` | Interfaccia della predizione, per poterla sostituire (es. un piccolo modello ONNX) |
| `Prediction/NGramPredictor.cs` | Predizione a n-grammi senza dipendenze: dizionario di frequenza più parole dell'utente in un vocabolario ordinato per il completamento, bigrammi e trigrammi per la parola successiva (di partenza da Tatoeba e dell'utente), apprendimento personale salvato in `%LOCALAPPDATA%\MonKey\prediction.txt` (italiano) o `prediction.<lingua>.txt`. Ordine a tre livelli: ciò che l'utente ha scritto dopo le parole precedenti (anche una volta), poi ciò che le segue in Tatoeba, poi la frequenza generica |
| `Prediction/LanguagePredictor.cs` | Una `NGramPredictor` per lingua di scrittura: la lingua di partenza subito, le altre in sottofondo la prima volta che si scelgono, poi in memoria; apprendimento in un file per lingua |
| `Prediction/NGramDictionary.cs` | Legge le coppie e terne di partenza `Dictionaries/<lingua>.ngrams.tsv` (`it`: 175.000 coppie e 216.000 terne, `en`: 195.000 e 232.000, dalle frasi di Tatoeba, CC BY 2.0 FR). Caricamento ~1,3 s e ~86 MB in Debug |
| `Prediction/FrequencyDictionary.cs` | Legge un dizionario di frequenza `Dictionaries/<lingua>.tsv` |
| `Prediction/Corrections.cs` | Correzioni degli accenti, da `Dictionaries/<lingua>.corrections.tsv` (736 coppie per l'italiano, controllate a mano, più 3 errori di codifica dei sottotitoli): la forma sbagliata si conta come la giusta nel dizionario e nelle parole apprese; scritta per intero, si vede suggerita la giusta, e accettandola si cancella la parte diversa |
| `Prediction/BlockedWords.cs` | Parole mai proposte, da `Dictionaries/<lingua>.blocked.txt` (`*` finale = prefisso) |
| `Dictionaries/` | Un dizionario per lingua, TSV `word<TAB>count` (formato e fonti in `SOURCES.md`). `it.tsv`: 49.070 parole, `en.tsv`: 46.968, da FrequencyWords (OpenSubtitles 2018), CC BY-SA 4.0. Le lingue di scrittura del tasto della barra sono quelle che hanno qui un `<lingua>.tsv`. Copiati accanto all'eseguibile |
| `tools/Convert-FrequencyWords.ps1` (nella radice del repository) | Converte una lista di FrequencyWords nel formato dei dizionari: per aggiungere una lingua |
| `tools/Build-TatoebaNGrams.py` | Genera `<lingua>.ngrams.tsv` dalle frasi di Tatoeba (Python, `python -I`); i filtri dei nomi di repertorio e delle serie generate sono pensati per l'italiano |
| `Prediction/TypingBuffer.cs` | Ciò che MonKey ha scritto dall'ultimo azzeramento: parola in corso, parole precedenti della frase; apprende ogni parola finita |
| `SplashView.cs` | Splash all'avvio, pannello sopra la tastiera nella stessa finestra (non ruba il fuoco): riquadro chiaro con angoli arrotondati, un terzo dello schermo, centrato sulla tastiera velata; dentro scritta MonKey in alto a sinistra, scimmietta al centro, logo Gea in basso a destra, tasto info in basso a sinistra (apre l'About; intanto la splash non scade e si chiude con l'About). 4 s, poi sfuma; un tocco la salta |
| `AboutView.cs` | Pagina About: riquadro chiaro come la splash (3/4 × 86% della finestra) sopra la tastiera velata, nella stessa finestra; a sinistra scritta, scimmietta, versione, licenza GPL-3.0, indirizzo del codice su GitHub, © Gea Informatica S.r.l.; a destra i crediti di componenti, dati e voci (da tenere allineati con `Licenses/README.md`); ✓ arancione in basso a destra, al rilascio |
| `Settings.cs` | Opzioni dell'utente in `%LOCALAPPDATA%\MonKey\settings.json` (JSON, nomi camelCase), salvate a ogni modifica con evento `Changed`; file mancante o rovinato = predefiniti, valori fuori dai limiti riportati dentro. Oggi: schermo della tastiera (`keyboardScreen`, "X,Y,larghezza,altezza" in pixel fisici; se non c'è più, il primo schermo non principale) primo avvio finito (`firstRunDone`) e controllo degli aggiornamenti (`checkUpdates`, assente = quello del setup); altezza della barra dei suggerimenti (0,28–0,8 di una fila, predefinita 0,36), che la vista applica subito; voce per lingua (`voices`: `it` → `serena`, `en` → `cori`; il vecchio `voice` si legge come voce italiana) e se segue la lingua di scrittura (`voiceFollowsTyping`, spento: parla nella lingua dell'interfaccia); senza una voce scelta, se la predefinita manca parla la prima disponibile della lingua, volume (1–10) e velocità (0,8 / 1 / 1,25); lente (`lensLevel`, 0 = spenta, 1–3 = 1,5× / 2× / 2,5×), tempo della pressione prolungata (`holdLevel`, 0–3 = 0,5 / 0,8 / 1,2 / 1,6 s, predefinito 0,5) e, a parte, con la lente accesa (`lensHoldLevel`, 0–2 = 1,2 / 1,6 / 2,0 s, predefinito 1,2), tempo di stabilità della lente (`steadyLevel`, 0–6 = 200–900 ms, predefinito 3 = 350 ms), lingua di scrittura (`typingLanguage`, assente = quella dell'interfaccia) e lingua dell'interfaccia (`interfaceLanguage`, assente = quella del setup o di Windows) |
| `OptionsView.cs` | Pagina opzioni (⚙): pannello che copre la tastiera nella stessa finestra, striscia alta quanto la barra più griglia 8 × 4 allineata ai tasti; colonna 1 tab a sola icona (voce, tastiera), info, che apre la pagina About, e in basso la scheda sistema (col segnale arancione se c'è un aggiornamento); ✓ arancione dove sulla tastiera c'è ⇄. Ogni tasto e ogni icona di riga ha sopra un testo guida nella lingua dell'interfaccia, in maiuscolo (VOCE, VOLUME, VELOCITÀ, PIÙ FORTE, PROVA, FATTO, ...; in `Localization/Strings.cs`): le icone restano, il testo le spiega. I tasti seguono il dito come sulla tastiera (scivolamento, rilascio, annullamento uscendo). Si apre sulla scheda voce, con le voci della lingua in cui parla (sigla sopra l'icona della riga): Serena / Riccardo, o Cori / Joe in inglese (grigia se mancano i file) / voce di Windows (icona del computer e nome; tocchi ripetuti passano da una voce di Windows all'altra, grigia se non ce ne sono), volume con − / + e gradini, velocità 0,8× / 1× / 1,25×, ▶ che legge una frase di prova nella lingua della voce; in fondo SEGUE LA TASTIERA ✓ / ✕ (non nel primo avvio). Scheda tastiera: altezza della barra con − / + e barra a gradini, la striscia in alto fa da anteprima con tre suggerimenti "Abc"; lente ✕ / 1,5× / 2× / 2,5×; TIENI PREMUTO 0,5 / 0,8 / 1,2 / 1,6 s, o 1,2 / 1,6 / 2,0 s con la lente accesa (pressione prolungata su ␣ e ⇄); solo con la lente accesa, MANO FERMA con − / + e barra a gradini (tempo di stabilità). Scheda sistema: ↻ (rifà il primo avvio), controllo automatico degli aggiornamenti ✓ / ✕, versione installata e tasto dell'aggiornamento (cerca, freccia giù con la versione nuova, riempimento durante lo scaricamento, scudo durante il controllo, triangolo se non riuscito); lingua dell'interfaccia, Italiano / English (nome nella lingua stessa). |
| `PhraseEditorWindow.cs` | Finestra di modifica delle frasi (✎ della pagina frasi): finestra normale, che prende il fuoco, al centro dello schermo delle applicazioni; una sola alla volta, si chiude con la tastiera. ✎ riporta la tastiera alle lettere normali e apre la finestra sul gruppo scelto, con una frase nuova vuota e il cursore già nella casella (aggiungere una frase non chiede clic); frecce su/giù nelle caselle cambiano elemento. Gruppi a sinistra, frasi a destra; sotto ogni elenco la casella per scrivere e i comandi a sola icona (aggiungi, elimina con secondo clic entro 3 s, su, giù, ▶). Invio in una frase (non vuota) ne aggiunge una sotto. Ogni modifica si salva subito (vuoti esclusi) |
| `Icons.cs` | Glifi delle icone dei comandi (⚙, ✕, ✓, −, +, tab) dal carattere Segoe Fluent Icons / Segoe MDL2 Assets; su macOS servirà un'altra fonte |
| `CloseConfirmView.cs` | Conferma della chiusura (✕ nella barra): riquadro sopra la tastiera velata, nella stessa finestra, largo e alto metà, in alto a destra; due tasti, Chiudi rosso a sinistra e Annulla a destra (sotto il dito che ha appena toccato ✕, così un doppio tocco annulla); partono al rilascio sullo stesso tasto |
| `Assets/` | Immagini incluse nell'eseguibile (`AvaloniaResource`, `avares://MonKey/Assets/...`: segue il nome dell'assembly): `Logo.png`, `MonKeyName.png`, `Gea.png`, ritagliate dai margini trasparenti degli originali in `img/` |
| `TouchpadArea.cs` | Area touchpad: 1 dito sposta, tocco = clic, 2 dita scorrono, tocco a 2 dita = clic destro. Ignora il mouse. Clic e rotellina partono appena finita la gestione del tocco (`AfterTouch`) |
| `CursorOverlay.cs` | Il cursore virtuale disegnato: freccia arancione trasparente al 30% (`ArrowOpacity`) in una finestrella trasparente, topmost, trasparente ai clic |
| `Input/VirtualCursor.cs` | Posizione del cursore virtuale, sempre fuori dallo schermo della tastiera |
| `Input/WindowsInputInjector.cs` | `SendInput`: testo Unicode, combinazioni di tasti virtuali (enum `Vk`), mouse, rotellina |
| `Input/IPasswordFieldWatcher.cs`, `Native/WindowsPasswordFieldWatcher.cs` | Dice se il campo col fuoco è una password (UI Automation via COM, su un thread a parte: avviso di cambio del fuoco più controllo ogni 500 ms). Mai il testo del campo |
| `tools/PasswordProbe/` (nella radice del repository, fuori dalla solution) | Programma di prova: scrive a video se il campo col fuoco è una password, per controllare un'applicazione |
| `Speech/ISpeech.cs` | Interfaccia della voce: voci disponibili, voce scelta, velocità, volume, `Speak` (interrompe la frase in corso), `Stop` |
| `Speech/CombinedSpeech.cs` | Più motori vocali dietro una `ISpeech`: le voci di tutti in un elenco, parla il motore della voce scelta (Piper o il sistema) |
| `Speech/SystemSpeech.cs`, `Speech/ISystemSynthesizer.cs` | Voce del sistema operativo come ripiego: testo intero sintetizzato su un altro thread, picco al volume scelto come Piper, poi all'uscita audio (ogni motore ha la sua) |
| `Native/SapiSynthesizer.cs` | Voci di Windows con SAPI 5 via COM (`dynamic`), senza pacchetti: le voci OneCore italiane (Cosimo, Elsa) indicando a SAPI la loro chiave di registro; le classiche solo se mancano. Identificativo = chiave del token; velocità come `Rate` (+10 ≈ 3×); ~60 ms per frase |
| `Speech/PiperSpeech.cs` | Voce con Piper (Serena e Riccardo italiane, Cori e Joe inglesi, scaricate dal setup a richiesta): carica in sottofondo la voce scelta (~1 s) e la tiene in memoria; sintesi frase per frase su un altro thread, così la prima frase suona mentre si calcola la seconda; la voce vecchia si chiude solo fra due frasi; errori solo nell'output di debug |
| `Speech/PiperVoice.cs` | Una voce Piper (modello ONNX + JSON): fonemi → id → ONNX Runtime → audio normalizzato; porting di piper-tts 1.9.2 (`voice.py`), id identici a Python su 40 frasi |
| `Speech/TextNormalizer.cs` | Testo pronto per espeak-ng (solo italiano): abbreviazioni (dott., sig.ra, ecc.), ore (8:05 → 8 e 5), date (25/12/2026), euro coi centesimi, ordinali (il 1° → primo) e gradi (5° → 5 gradi), unità dopo un numero (mg, ml, kg, ...), numeri lunghi o con lo zero davanti cifra per cifra; toglie emoticon e faccine ASCII (la voce non le legge) |
| `Speech/Espeak.cs` | Fonemi IPA da espeak-ng con `espeak_TextToPhonemesWithTerminator` (punteggiatura e fine frase), come `phonemize_espeak.py` di Piper |
| `Speech/IAudioOutput.cs` | Uscita audio per piattaforma: blocchi accodati, `Stop` |
| `Native/WaveOutPlayer.cs` | Uscita audio Windows con waveOut (PCM 16 bit mono, dispositivo predefinito), blocchi liberati appena suonati |
| `tools/Get-PiperVoices.ps1`, `tools/Build-EspeakNg.ps1` | Preparano `third_party/` (fuori da git): voci da Hugging Face con impronte SHA-256; espeak-ng al commit di Piper `724808c`, libreria condivisa con runtime C statico, più `espeak-ng-data`. Il progetto li copia accanto all'eseguibile (`Voices/`, `espeak-ng.dll`, `espeak-ng-data/` con i soli dati dell'italiano: per un'altra lingua vanno aggiunti nel `.csproj`) |
| `Native/Win32.cs` | Dichiarazioni P/Invoke |

## Decisioni tecniche (e perché)

1. **La tastiera non prende mai il fuoco.** Lo fanno:
   - lo stile `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST`;
   - un subclass della finestra che risponde `MA_NOACTIVATE` a `WM_MOUSEACTIVATE` e `PA_NOACTIVATE` a `WM_POINTERACTIVATE`.

   Tutti i pulsanti hanno `Focusable = false`.

   Questo vale contro le altre applicazioni, non fra finestre di MonKey: con la finestra di modifica delle frasi in primo piano, un tocco sulla tastiera la attiva lo stesso (stesso thread). Per questo, se la tastiera riceve `WM_ACTIVATE`, il primo piano torna subito alla finestra di prima, e Avalonia vi rimette il cursore di testo; chiusa la finestra di modifica, torna all'applicazione che lo aveva prima di ✎.
2. **Il tocco non deve diventare mouse.** Avalonia riceve il tocco come `WM_POINTER*`; se un evento non risulta gestito lo passa a `DefWindowProc`, e Windows lo trasforma in mouse spostando il cursore sul 16".
   - La finestra registra handler di bubble con `handledEventsToo` che marcano gestito ogni evento non-mouse.
   - La finestra controlla gli eventi mouse nati dal tocco (firma `0xFF515700` in `GetMessageExtraInfo`): non devono esserci; se compaiono, li scrive nell'output di debug.
3. **Il touchpad guida un cursore virtuale, non il cursore di sistema.** Prima si inviavano movimenti relativi, ma durante il tocco il cursore di sistema finiva sotto il dito.
   - Ora il touchpad muove la freccia arancione, con coordinate assolute in pixel fisici, confinata fuori dallo schermo della tastiera.
   - Il cursore di sistema si porta sulla punta (`SetCursorPos`) **solo prima di un clic o della rotellina**.
   - Clic e rotellina si inviano **dopo** la gestione del tocco (`Dispatcher.UIThread.Post`), non dentro: inviati mentre Avalonia gestisce ancora il rilascio del dito, nelle finestre di MonKey stessa (finestra di modifica delle frasi) vanno persi. Nelle altre applicazioni arrivavano comunque.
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
7. **Predizione senza vedere il testo.** MonKey non può leggere il testo dell'app di destinazione, quindi i suggerimenti si basano su un buffer interno di ciò che ha inviato (`TypingBuffer`). Il buffer segue lettere, simboli, spazio e ⌫, e si azzera quando il cursore di testo potrebbe essersi spostato:
   - Invio (dopo aver appreso l'ultima parola), frecce, Tab, Del, tasti F e ogni combinazione;
   - clic e rotellina dal touchpad;
   - cambio di finestra attiva.

   **Campi password** (`KeyboardController.ProtectsPassword`): non si tiene, non si impara e non si suggerisce niente, e il buffer riparte da zero all'entrata e all'uscita. Nella barra un lucchetto arancione prende il posto dei suggerimenti, in tutte le pagine tranne quella delle frasi; è un segnale, non un tasto. Non in modalità voce (il testo va nella striscia).
   - Con "mostra password" il campo diventa testo normale: resta protetto finché non si cambia finestra, riconosciuto dall'identificativo o da posizione e nome (Windows Forms ricrea il campo).
   - Se l'applicazione non dichiara il campo (terminali, desktop remoto, app come amministratore) MonKey si comporta come in un campo normale.
   - Il lucchetto può arrivare col dito giù: la barra cambia subito, i tasti si ridisegnano al rilascio, per non perdere il tasto.

   Predizione a n-grammi (opzione scelta fra quattro, senza LLM), dietro `IWordPredictor`. Si apprendono solo parole di sole lettere, da 2 a 30 caratteri.
8. **Lente per chi non riesce a colpire tasti di queste dimensioni.** Con la modalità accesa (scheda tastiera delle opzioni, salvata in `settings.json`), appena la mano tocca, la griglia dei tasti si ingrandisce **attorno al dito** (1,5×, 2× o 2,5×, scelti nelle opzioni): il tasto sotto il dito resta fermo e per passare al vicino serve un movimento più ampio, così piccoli tremori non cambiano tasto. Non l'effetto del dock di macOS, dove i tasti vicini si spostano mentre il dito si muove.
   - **Tempo di stabilità** (`Settings.SteadyTime`, 350 ms): con la lente un tocco breve non scrive mai, perché chi la usa tocca i tasti per sbaglio mentre appoggia la mano. Il tasto si illumina solo dopo 350 ms di contatto **ininterrotto** (i contatti non si sommano) e parte solo dopo altri 350 ms di distacco. Tasto illuminato = tasto che partirà; se non se n'è illuminato nessuno, la lente si chiude senza scrivere.
   - Un distacco più breve continua lo stesso gesto, con la lente ferma dov'era; un contatto breve dopo l'illuminazione non cambia il tasto illuminato (tremore mentre si alza la mano).
   - Contano tutti i contatti della mano: il distacco vale quando non ce n'è più nessuno. Se si stacca quello seguito, si segue l'ultimo arrivato fra gli altri, che deve stabilizzarsi a sua volta.
   - Regolabile nella scheda tastiera (MANO FERMA, visibile solo con la lente accesa): 200 / 250 / 300 / **350** / 500 / 700 / 900 ms, col predefinito al centro. Lo stesso valore vale per contatto e distacco.
   - Su ␣ e ⇄ si somma alla pressione prolungata. Illuminato il tasto passa ancora **un secondo senza riempimento** (`LensHoldDelay`): vederlo subito disorientava, e intanto si può staccare con calma per un semplice tocco. Con la lente accesa TIENI PREMUTO propone solo 1,2 / 1,6 / 2,0 s (predefinito 1,2, quindi 350 + 1000 + 1200 ms dal contatto), con una scelta separata: spegnendo la lente torna quella di prima.
   - Nella fascia del 15% vicino a un bordo la griglia scorre (più veloce verso il bordo), a contatto stabile, senza mai lasciare vuoti.
   - Il bordo non serve più per annullare: la barra non si ingrandisce e al posto della lingua, di ⚙ e della ✕ di chiusura mostra un ✕; rilasciare lì non invia niente.
   - L'ingrandimento parte anche su ␣ e ⇄, ma non sulla barra (suggerimenti, tasto della lingua), dove però vale lo stesso il tempo di stabilità. Nella pagina touchpad non vale niente di tutto questo; ⚙ e ✕ della barra sono pulsanti a parte e partono al tocco.
   - Durante il gesto la tastiera non si ridisegna (es. cambio di finestra attiva): si perderebbe il tasto illuminato.
9. **Limite noto: UIPI.** Un processo normale non può inviare input alle app avviate come amministratore, né salire sopra il menu Start e altre interfacce di sistema. La soluzione è `uiAccess=true` nel manifest, con l'eseguibile firmato e installato in Program Files: da affrontare nel passaggio dal prototipo all'app vera. Le schermate UAC e di login restano comunque irraggiungibili.

## Layout della tastiera

Sopra la griglia c'è una **barra bassa** (circa 0,36 dell'altezza di una fila, ~14 mm sul 16"):

- colonne 1–6: **3 suggerimenti** larghi due colonne; la parte già scritta è in grigio. Un tocco completa la parola e aggiunge uno spazio, che si toglie da solo se il tasto successivo è `. , ; : ! ? )`; seguono la stessa regola dei tasti (rilascio, scivolamento). Compaiono solo nelle pagine di scrittura (lettere e simboli rapidi): nelle altre la barra resta vuota, così i tasti non cambiano altezza;
- colonna 7: tasto della **lingua di scrittura** (sigla e globo, "IT" / "EN"), in tutte le pagine: un tocco passa alla lingua successiva, che resta salvata. Cambia predizione (dizionari e apprendimento separati: chi scrive alterna spesso italiano e inglese) e simboli; la voce solo con SEGUE LA TASTIERA acceso. Una lingua si carica in sottofondo la prima volta (~1,4 s, intanto niente suggerimenti) e poi resta in memoria (`Prediction/LanguagePredictor.cs`). La lente sta nella scheda tastiera delle opzioni;
- colonna 8: ⚙ (opzioni) e una grande ✕ rossa (chiudi), metà colonna ciascuno, con icone del carattere di Windows (`Icons`);
- con la lente attiva, le colonne 7–8 diventano un ✕ che annulla.

La griglia è di **8 colonne × 4 file** a tutto schermo. Il tasto **⇄** sta sempre in fondo a destra:

- **tocco**: dalle lettere apre le funzioni; da tutte le altre pagine riporta alle lettere;
- **pressione prolungata** (500 ms, regolabile nella scheda tastiera delle opzioni fino a 1,6 s; con la lente accesa da 1,2 a 2,0 s, il tasto si riempie dal basso mentre lo tieni): apre il touchpad. Staccando prima vale come tocco.
- un piccolo mouse arancione nell'angolo in alto a destra dice che tenendolo si apre il touchpad (così il fumetto su ␣ per le frasi): simboli, non parole.

**Pagina 1, lettere**:

- alfabeto in ordine A–Z, 8 per fila (i tasti sono circa 44 × 47 mm su un 16");
- ultima fila: `Y Z Symbol ␣(2) ⌫ ↵ ⇄`; Symbol apre i simboli rapidi (Del sta nella pagina funzioni);
- le lettere sono minuscole e diventano maiuscole sui tasti quando Caps è attivo.

**Simboli** (tasto Symbol della pagina lettere): stesso layout delle lettere, due sottopagine da 26 nei posti di a–z, una fila per tipo:

```
1/2:  .  ,  ?  !  :  ;  '  "        2/2:  +  =  *  %  <  >  &  #
      (  )  [  ]  -  _  /  \              {  }  $  £  |  ~  ^  `
      è  é  à  ò  ù  ì  ç  °              «  »  §  …  –  ×  ÷  ±
      @  €  1/2  ␣(2)  ⌫  ↵  ⇄            ²  ³  2/2  ␣(2)  ⌫  ↵  ⇄
```

- le accentate stanno nella 1/2 per chi scrive in italiano; con Caps diventano maiuscole (È, À, ...). In inglese la terza fila della 1/2 è `& # * + = % $ £` e la prima della 2/2 `é è à ç ö ü ñ °` (prestiti e nomi), con `< >` al posto di `$ £` nella seconda;
- il tasto `1/2` / `2/2` sta dove nelle lettere c'è Symbol e cambia sottopagina; si riparte sempre da 1/2;
- dopo un simbolo la tastiera torna da sola alle lettere; ␣, ⌫ e ↵ invece restano sulla pagina; alle lettere si torna anche con ⇄.

**Frasi pronte** (pressione prolungata su ␣, 500 ms, con riempimento come ⇄; staccando prima vale come spazio): al posto della tastiera, per far parlare la voce.

```
gruppo 1 | frase (3 colonne) | frase (3 colonne) | ✎
gruppo 2 | frase             | frase             | ■
gruppo 3 | frase             | frase             | ABC + altoparlante
gruppo 4 | frase             | frase             | ABC
```

- un tocco su una frase la fa dire (interrompendo quella in corso) e la pagina resta aperta;
- la barra in alto mostra le ultime 3 frasi dette: un tocco le ripete;
- oltre 8 frasi in un gruppo l'ultimo posto diventa 1/2; oltre 4 gruppi la colonna 1 ne mostra 3 e la quarta casella cambia blocco;
- ■ ferma la voce; ABC torna alle lettere (al posto di ⇄);
- ✎ apre la finestra di modifica di gruppi e frasi sullo schermo delle applicazioni;
- con la lente accesa ␣ si ingrandisce come gli altri tasti e il riempimento comincia un secondo dopo che si è illuminato (come ⇄).

**Modalità voce** (ABC con l'altoparlante nella pagina frasi): le lettere, con una **striscia del testo** sopra la barra (la barra diventa alta il doppio e i tasti si abbassano un po').

- lettere, simboli, emoticon, suggerimenti, ␣ e ⌫ vanno alla striscia e non all'applicazione; ↵ (arancione con l'altoparlante) fa dire il testo, lo cancella e lo mette fra le ultime frasi dette; ␣ è arancione;
- i suggerimenti funzionano come sempre e le parole si imparano; clic e cambio di finestra non azzerano il testo (sta in MonKey);
- gli altri tasti (frecce, combinazioni con Ctrl, Alt, tasti F, clic) vanno all'applicazione come sempre;
- a destra della striscia 💬 (arancione) apre le frasi; la modalità resta accesa cambiando pagina; la spegne ABC della pagina frasi; il testo non detto resta nella striscia per la volta dopo.

**Touchpad** (pressione prolungata su ⇄): occupa le colonne 1–7. Ultima colonna, dall'alto: clic destro, clic sinistro, un posto **libero apposta** che separa i clic da ⇄, poi ⇄. I due tasti di clic mostrano un mouse disegnato in vettoriale (`KeyIcon`), con il pulsante da premere in arancione come il cursore virtuale. I clic partono sulla punta del cursore virtuale.

**Pagina 2, funzioni** (32 tasti singoli, come le altre pagine):

```
Esc  | PrtSc | Del | Fn     | 1 | 2 | 3 | Symbol
Tab  | Win   | Alt | Alt Gr | 4 | 5 | 6 | ⌫
Caps | Home  | ↑   | End    | 7 | 8 | 9 | ↵
Ctrl | ←     | ↓   | →      | * | 0 | # | ⇄
```

- colonne 1–4 disposte come su un PC: prima colonna Esc, Tab, Caps, Ctrl; frecce a T rovesciata in basso, Home ed End ai lati di ↑;
- colonne 5–7: tastierino telefonico; con un modificatore attivo le cifre partono come combinazione (Ctrl, poi 1 = Ctrl+1);
- colonna 8 fissa: 😀 (apre le emoticon), ⌫, ↵, ⇄.

- **Caps, Ctrl, Alt e Alt Gr sono agganciati**, perché chi ha difficoltà motorie non può tenere premuti due tasti insieme:
  - primo tocco: attivi per il tasto successivo (blu), e la tastiera torna alle lettere;
  - secondo tocco: bloccati (arancione), e la tastiera torna alle lettere;
  - terzo tocco: spenti.
- Caps vale come Shift nelle combinazioni (Caps + freccia seleziona).
- Alt Gr si invia come Alt destro (`VK_RMENU`).
- **Fn** trasforma il tastierino in F1–F12 e Home/End in PgUp/PgDn. Resta evidenziato (blu) finché è attivo; un secondo tocco lo spegne, e si spegne da solo dopo un tasto F.

**Pagina 3, emoticon** (tasto 😀 della pagina funzioni): due sottopagine da 28 emoticon sulle colonne 1–7, disegnate a colori (carattere `Segoe UI Emoji`, stile `KeyStyle.Emoji`):

- colonna 8, fissa: `1/2` / `2/2`, ⌫, ␣, ⇄;
- la pagina resta aperta dopo un'emoticon (spesso se ne mettono più di una), finché non si tocca ⇄.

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
  - digitazione al rilascio con correzione scivolando: visibilità dell'evidenziazione e comodità dell'annullamento uscendo dalla tastiera;
  - lente: tempo di stabilità (350 ms, contatto e distacco) e sua regolazione, zoom immediato al contatto, palmo appoggiato con più contatti, livelli di ingrandimento, fascia (15%) e velocità dello scorrimento, raggiungibilità del ✕; con la mano appoggiata, se seguire il primo contatto (oggi, finché non si stacca) o il punto medio dei contatti.
- Rischio d'uso: ⌫ e ↵ sono adiacenti e ↵ è largo una lettera. Se gli errori sono frequenti si valutano un distacco o una pressione prolungata su Invio.
- Predizione:
  - prove al tocco dei suggerimenti e della barra da ~14 mm;
  - altezza della barra: opzione in `settings.json` (`suggestionBarHeight`), regolabile dalla scheda tastiera della pagina opzioni; i caratteri della barra la seguono;
  - inglese (27/12/2026): dizionario, n-grammi (minimo 5 occorrenze), parole bloccate scritte a mano (contrazioni spezzate comprese), "I" sempre maiuscolo. Limite: MonKey divide le parole all'apostrofo, quindi "don't", "I'm" non si suggeriscono (si scrivono lettera per lettera). Da provare al tocco: tasto lingua, simboli inglesi, voci Cori e Joe, opzione SEGUE LA TASTIERA, lente nelle opzioni;
  - lingua dell'interfaccia (27/12/2026): scelta nel setup e nella scheda sistema delle opzioni; cambia testi, frasi di partenza (se non toccate) e voce. Da provare: setup in inglese con Cori scaricata, cambio di lingua dalle opzioni. Il primo avvio non chiede la lingua;
  - la lista viene da sottotitoli di film: le parolacce sono escluse da `it.blocked.txt` (108 parole del dizionario). Restano proponibili apposta le parole mediche usate anche come insulto ("spastico") e gli insulti lievi;
  - CC BY-SA 4.0 del dizionario: attribuzione in `SOURCES.md`, in `Licenses/README.md` e nella pagina About, stessa licenza per il file modificato;
  - riservatezza: le parole scritte con MonKey finiscono nel file di apprendimento, tranne nei campi password riconosciuti. Dove il campo non si riconosce (terminali, desktop remoto) servirebbe un tasto per sospendere l'apprendimento a mano: da valutare;
  - campi password: provati al tocco dall'utente (28/12/2026).
- **Pagina opzioni e voce** (mockup concordato il 26/12/2026, a piccoli passi). Fatto: ⚙ e grande ✕ nella barra (niente parole sui comandi, per poter tradurre l'app), pannello con i tab e ✓, schede voce e tastiera, voce Piper in .NET, pagina About (da opzioni e splash), correzione del testo prima di espeak-ng, dati di espeak-ng ridotti all'italiano (0,9 MB invece di 19), voce di Windows come ripiego (terza casella della scheda voce). Da provare al tocco: scheda voce (scelta, volume, velocità, ▶) e qualità della voce dalle casse; spessore delle icone. Resta:
  - frasi pronte (mockup v3 concordato): fatte pagina frasi, modalità voce e finestra di modifica (da provare). Con un solo schermo la finestra di modifica finisce sotto la tastiera (topmost);
  - primo uso della voce subito dopo l'avvio: ~2,4 s se la voce sta ancora caricando (poi ~0,1–0,3 s).
- Passaggio all'app vera: setup di prova e primo avvio fatti e provati dall'utente (installazione, schermo, tocco con `MultiDigiMon.exe -touch`, voce, fine); eseguibile rinominato `MonKey.exe` (il setup toglie i file `MonKey.Spike.*` delle installazioni precedenti); resta il certificato di firma da decidere con Gea.
- Porting macOS: implementazioni di invio input e di finestra non attivante dietro interfacce comuni.
