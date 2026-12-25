# Dizionari di MonKey

Un file per lingua, `<codice BCP 47>.tsv`: UTF-8, TSV con intestazione `word<TAB>count`,
parole in minuscolo di sole lettere, ordinate per frequenza decrescente.
Si generano con `tools/Convert-FrequencyWords.ps1`.

Accanto a ogni dizionario può esserci `<codice>.blocked.txt`: parole che la predizione non propone
mai (volgarità, bestemmie, insulti discriminatori). Una per riga, `#` per i commenti, `*` finale
per bloccare tutte le parole che iniziano così. Lo scriviamo noi, non viene dalla fonte del dizionario.

| File | Fonte | Licenza |
|---|---|---|
| `it.tsv` | [FrequencyWords](https://github.com/hermitdave/FrequencyWords) di Hermit Dave, lista `content/2018/it/it_50k.txt`, ricavata dai sottotitoli di [OpenSubtitles2018](http://opus.nlpl.eu/OpenSubtitles2018.php) | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `it.blocked.txt` | Scritto per MonKey | Come il codice del progetto |

Modifiche rispetto all'originale: parole portate in minuscolo, scartate le righe che non sono
di sole lettere (forme elise come `l'`, parole con cifre o segni), duplicati sommati,
formato convertito in TSV. Il file modificato resta sotto CC BY-SA 4.0.
