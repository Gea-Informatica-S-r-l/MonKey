# Dizionari di MonKey

Un file per lingua, `<codice BCP 47>.tsv`: UTF-8, TSV con intestazione `word<TAB>count`,
parole in minuscolo di sole lettere, ordinate per frequenza decrescente.
Si generano con `tools/Convert-FrequencyWords.ps1`.

Accanto a ogni dizionario può esserci `<codice>.blocked.txt`: parole che la predizione non propone
mai (volgarità, bestemmie, insulti discriminatori). Una per riga, `#` per i commenti, `*` finale
per bloccare tutte le parole che iniziano così. Lo scriviamo noi, non viene dalla fonte del dizionario.

E può esserci `<codice>.corrections.tsv`: correzioni di ortografia, TSV con intestazione `wrong<TAB>right`
e `#` per i commenti. In italiano servono per gli accenti, perché i sottotitoli li omettono spesso
("perche" è più frequente di "perché"). All'avvio le occorrenze della forma sbagliata si sommano a quella
giusta; lo stesso vale per le parole apprese, e chi scrive la forma sbagliata per intero vede suggerita
quella giusta. L'elenco è controllato a mano: restano fuori le coppie in cui anche la forma senza
accento è una parola (lavoro/lavorò, papa/papà, terra/terrà).

E `<codice>.ngrams.tsv`: le parole che seguono una o due parole, per suggerire la parola successiva
prima che MonKey abbia imparato le abitudini di chi scrive. TSV con intestazione `context<TAB>word<TAB>count`,
contesto di una parola o di due separate da uno spazio. Si genera con `tools/Build-TatoebaNGrams.py`
dalle frasi di Tatoeba, spezzate come fa MonKey (il contesto riparte dopo `. ! ?`), con gli accenti
corretti e senza le parole escluse. Si tengono le coppie e terne viste almeno 3 volte. Restano fuori
i nomi di repertorio di Tatoeba (Tom, Mary, Boston, ...) e una serie di 40.000 frasi generate in massa
("Andiamo a costruire scuole in Bulgaria").

| File | Fonte | Licenza |
|---|---|---|
| `it.tsv` | [FrequencyWords](https://github.com/hermitdave/FrequencyWords) di Hermit Dave, lista `content/2018/it/it_50k.txt`, ricavata dai sottotitoli di [OpenSubtitles2018](http://opus.nlpl.eu/OpenSubtitles2018.php) | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `it.blocked.txt` | Scritto per MonKey | Come il codice del progetto |
| `it.ngrams.tsv` | Frasi italiane di [Tatoeba](https://tatoeba.org) (export `ita_sentences.tsv.bz2` del 25/12/2026), © i rispettivi autori su tatoeba.org | [CC BY 2.0 FR](https://creativecommons.org/licenses/by/2.0/fr/) |
| `it.corrections.tsv` | Scritto per MonKey, a partire dalle coppie con e senza accento di `it.tsv` | Come il codice del progetto |
| `en.tsv` | [FrequencyWords](https://github.com/hermitdave/FrequencyWords) di Hermit Dave, lista `content/2018/en/en_50k.txt` (scaricata il 27/12/2026, SHA-256 `5351ff40…cfb458`), ricavata dai sottotitoli di [OpenSubtitles2018](http://opus.nlpl.eu/OpenSubtitles2018.php) | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| `en.blocked.txt` | Scritto per MonKey, in parte dalla lista `en` di [LDNOOBW](https://github.com/LDNOOBW/List-of-Dirty-Naughty-Obscene-and-Otherwise-Bad-Words) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| `en.ngrams.tsv` | Frasi inglesi di [Tatoeba](https://tatoeba.org) (export `eng_sentences.tsv.bz2` del 26/12/2026), © i rispettivi autori su tatoeba.org | [CC BY 2.0 FR](https://creativecommons.org/licenses/by/2.0/fr/) |

Inglese: le frasi sono molte di più (2 milioni contro le italiane), quindi si tengono le coppie e terne viste
almeno 5 volte (`Build-TatoebaNGrams.py ... 5`, con un file di correzioni vuoto); fuori anche i nomi di
repertorio inglesi (Sami e Layla, Ziri e Rima, ...). I sottotitoli scrivono le contrazioni spezzate
("don't" = "don" + "t"), come MonKey che divide le parole all'apostrofo: i pezzi (`don`, `t`, `dont`, ...)
stanno in `en.blocked.txt`, così non vengono proposti. Non c'è `en.corrections.tsv`.

Modifiche rispetto all'originale: parole portate in minuscolo, scartate le righe che non sono
di sole lettere (forme elise come `l'`, parole con cifre o segni), duplicati sommati,
formato convertito in TSV. Il file modificato resta sotto CC BY-SA 4.0.
