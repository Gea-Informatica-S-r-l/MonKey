# Licenze di MonKey e dei componenti

MonKey è software libero, distribuito con la licenza **GNU GPL-3.0** (`GPL-3.0.txt`).
© Gea Informatica S.r.l. Codice sorgente: https://github.com/Gea-Informatica-S-r-l/MonKey

## Componenti

| Componente | Licenza | File |
|---|---|---|
| .NET | MIT | `dotnet-MIT.txt` |
| Avalonia | MIT | `Avalonia-MIT.txt` |
| ONNX Runtime | MIT | `OnnxRuntime-MIT.txt`, avvisi di terze parti in `OnnxRuntime-ThirdPartyNotices.txt` |
| Piper (https://github.com/OHF-Voice/piper1-gpl): MonKey ne riprende in C# la preparazione dei fonemi e la sintesi | GPL-3.0 | `GPL-3.0.txt` |
| espeak-ng (https://github.com/espeak-ng/espeak-ng), compilato dal commit 724808c usato da Piper | GPL-3.0; `getopt.c` BSD-2-Clause; dati Unicode con licenza Unicode | `GPL-3.0.txt`, `espeak-ng-BSD-2-Clause.txt`, `espeak-ng-Unicode.txt` |

Il setup installa anche, solo se manca o è più vecchio della 14.40, il **runtime Microsoft Visual C++ 2015-2022 (x64)** (`vc_redist.x64.exe`), che serve a ONNX Runtime. È il pacchetto ridistribuibile ufficiale di Microsoft, con la sua licenza: si installa come componente di sistema, a parte, e non fa parte di MonKey (non si toglie disinstallando MonKey, perché può servire ad altri programmi).

## Dati

| Dati | Fonte | Licenza |
|---|---|---|
| Dizionari di frequenza italiano e inglese | FrequencyWords di Hermit Dave (https://github.com/hermitdave/FrequencyWords), dai sottotitoli di OpenSubtitles 2018; modificato (vedi `Dictionaries/SOURCES.md`) | CC BY-SA 4.0, https://creativecommons.org/licenses/by-sa/4.0/ |
| Coppie e terne di parole | Frasi italiane e inglesi di Tatoeba (https://tatoeba.org), © i rispettivi autori | CC BY 2.0 FR, https://creativecommons.org/licenses/by/2.0/fr/ |
| Parole bloccate inglesi (`Dictionaries/en.blocked.txt`) | Scritte per MonKey, in parte dalla lista inglese di LDNOOBW (https://github.com/LDNOOBW/List-of-Dirty-Naughty-Obscene-and-Otherwise-Bad-Words) | CC BY 4.0, https://creativecommons.org/licenses/by/4.0/ |

## Voci (Piper, https://huggingface.co/rhasspy/piper-voices)

| Voce | Dataset | Licenza |
|---|---|---|
| Serena (`it_IT-serena-high`) | committa/serena-synthetic-it-27h | CC BY 4.0, https://creativecommons.org/licenses/by/4.0/ |
| Riccardo (`it_IT-riccardo-x_low`) | M-AILABS Speech Dataset | licenza M-AILABS (tipo BSD), https://www.caito.de/2019/01/03/the-m-ailabs-speech-dataset/ |
| Cori (`en_GB-cori-high`) | registrazioni di LibriVox (https://librivox.org), modello di Bryce Beattie | pubblico dominio |
| Joe (`en_US-joe-medium`) | OHF-Voice/voice-datasets (https://github.com/OHF-Voice/voice-datasets), dal modello di base rdh (CC0) | CC0 1.0, https://creativecommons.org/publicdomain/zero/1.0/ |
