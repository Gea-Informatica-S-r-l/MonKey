# MonKey

Tastiera virtuale per schermo touch pensata per persone con difficoltà motorie: tasti molto grandi,
digitazione al rilascio con correzione scivolando, lente d'ingrandimento, predizione delle parole,
touchpad per il puntatore e una voce (Piper) con frasi pronte per chi non riesce a parlare.

Scenario di riferimento: uno schermo touch da 16" dedicato alla tastiera e le applicazioni su un secondo schermo.
MonKey invia tasti, combinazioni e movimenti del puntatore all'applicazione che ha il fuoco, senza mai prenderlo.

**Stato:** prototipo per Windows (`src/MonKey.Spike`); macOS in seguito.

## Compilare ed eseguire

Serve il .NET SDK 10.

```powershell
dotnet run --project src/MonKey.Spike          # tastiera sul primo schermo non principale
dotnet run --project src/MonKey.Spike -- 1     # indice dello schermo esplicito
```

La voce ha bisogno di file che non stanno nel repository, in `third_party/`; senza, MonKey funziona muto:

```powershell
pwsh tools/Get-PiperVoices.ps1    # voci Serena e Riccardo (~140 MB)
pwsh tools/Build-EspeakNg.ps1     # espeak-ng compilato (serve Visual Studio con C++ e CMake)
```

## Licenza

MonKey è software libero: GNU GPL-3.0 (`LICENSE`). © Gea Informatica S.r.l.
Licenze dei componenti, dei dati e delle voci: `src/MonKey.Spike/Licenses/README.md`.
