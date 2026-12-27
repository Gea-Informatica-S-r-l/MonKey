# MonKey

**Italiano** · [English](README.en.md)

Tastiera virtuale per schermo touch pensata per persone con difficoltà motorie: tasti molto grandi,
digitazione al rilascio con correzione scivolando, lente d'ingrandimento, predizione delle parole,
touchpad per il puntatore e una voce (Piper) con frasi pronte per chi non riesce a parlare.

Scenario di riferimento: uno schermo touch da 16" dedicato alla tastiera e le applicazioni su un secondo schermo.
MonKey invia tasti, combinazioni e movimenti del puntatore all'applicazione che ha il fuoco, senza mai prenderlo.

**Stato:** prototipo per Windows (`src/MonKey.Spike`); macOS in seguito.

<img width="1914" height="1080" alt="image" src="https://github.com/user-attachments/assets/a8bd09ae-a307-4918-a9fd-6f7e31a3b90a" />


## Installare su Windows

Serve Windows 10 o 11 a 64 bit. Non serve installare altro: il setup contiene tutto, voce compresa.

1. Dalla pagina [Releases](https://github.com/Gea-Informatica-S-r-l/MonKey/releases/latest) scarica
   `MonKey-Setup-<versione>.exe` (circa 140 MB).
2. Apri il file. Per ora il setup **non è firmato**: Windows SmartScreen mostra "PC protetto da Windows".
   Scegli **Ulteriori informazioni**, poi **Esegui comunque**. Windows chiede poi il permesso di amministratore
   ("editore sconosciuto"): rispondi **Sì**.
3. Segui la procedura, in italiano:
   - accetta la licenza GPL-3.0;
   - scegli le voci: Serena è inclusa, Riccardo (voce maschile, 28 MB) si scarica da internet se spunti la casella;
   - scegli le opzioni: icona sul desktop, avvio di MonKey all'accesso a Windows, controllo degli aggiornamenti.
4. Alla fine lascia spuntato **Avvia MonKey adesso**.

MonKey si installa in `C:\Program Files\MonKey`, per tutti gli utenti del computer.

### Primo avvio

Al primo avvio una procedura a tasti grandi aiuta a:

1. **scegliere lo schermo della tastiera**: su ogni schermo compare un numero; tocca (o clicca) ✓ su quello dove
   vuoi la tastiera;
2. **provare il tocco**: tocca il cerchio sullo schermo della tastiera. Se Windows porta il tocco sull'altro
   schermo, **Abbina il tocco** apre lo strumento di Windows (chiede il permesso di amministratore): tocca lo
   schermo touch quando te lo chiede, e premi Invio sugli altri;
3. **scegliere la voce**, il volume e la velocità, con ▶ per provarla.

Le scelte si cambiano poi dalle opzioni (⚙ in alto a destra); la procedura si rifà da **Sistema → Rifai la
configurazione**.

### Aggiornamenti

Se il controllo degli aggiornamenti è attivo, MonKey cerca una versione nuova all'avvio e una volta al giorno.
Quando c'è, compare su ⚙ un cerchio arancione con due frecce: apri le opzioni, scheda **Sistema**, e tocca **Aggiorna**.
MonKey scarica il setup, ne controlla l'impronta, chiede il permesso di amministratore e si riapre aggiornato.
Il controllo si spegne dalla stessa scheda.

### Disinstallare

Da **Impostazioni → App → App installate → MonKey → Disinstalla**. Alla fine viene chiesto se cancellare anche
frasi pronte, parole imparate e opzioni (in `%LOCALAPPDATA%\MonKey`): rispondi No se pensi di reinstallarlo.

## Compilare ed eseguire

Serve il .NET SDK 10.

```powershell
dotnet run --project src/MonKey.Spike          # primo avvio guidato la prima volta, poi lo schermo scelto lì
dotnet run --project src/MonKey.Spike -- 1     # indice dello schermo esplicito, niente primo avvio
```

La voce ha bisogno di file che non stanno nel repository, in `third_party/`; senza, MonKey funziona muto:

```powershell
pwsh tools/Get-PiperVoices.ps1    # voci Serena e Riccardo (~140 MB)
pwsh tools/Build-EspeakNg.ps1     # espeak-ng compilato (serve Visual Studio con C++ e CMake)
```

Il setup si crea con `pwsh installer/Build-Setup.ps1` (serve Inno Setup 6.7) e si pubblica come release con
`pwsh installer/Publish-Release.ps1` (serve GitHub CLI): dettagli in `CLAUDE.md`, sezione "Setup per Windows".

## Licenza

MonKey è software libero: GNU GPL-3.0 (`LICENSE`). © Gea Informatica S.r.l.
Licenze dei componenti, dei dati e delle voci: `src/MonKey.Spike/Licenses/README.md`.
