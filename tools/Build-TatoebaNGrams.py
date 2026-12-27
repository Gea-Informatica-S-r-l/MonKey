"""Conta coppie e terne di parole nelle frasi di Tatoeba, spezzate come fa MonKey (TypingBuffer),
e scrive Dictionaries/<lingua>.ngrams.tsv: contesto (1 o 2 parole) <TAB> parola successiva <TAB> occorrenze.

Fonte: https://downloads.tatoeba.org/exports/per_language/ita/ita_sentences.tsv.bz2 (CC BY 2.0 FR).
Uso:   python -I tools/Build-TatoebaNGrams.py <ita_sentences.tsv.bz2> <it.corrections.tsv> <it.blocked.txt> <it.ngrams.tsv> [minimo]
       minimo = occorrenze minime di coppie e terne (predefinito 3; per l'inglese 5, che ha molte più frasi).
       Per l'inglese: eng_sentences.tsv.bz2 e un file di correzioni con la sola intestazione "wrong<TAB>right".

I filtri dei nomi di repertorio e delle serie generate sono pensati per l'italiano:
per un'altra lingua vanno rivisti guardando i risultati.
"""
import bz2
import re
import sys
from collections import Counter

source, corrections_path, blocked_path, out = sys.argv[1:5]
minimum = int(sys.argv[5]) if len(sys.argv) > 5 else 3

corrections = {}
for line in open(corrections_path, encoding="utf-8"):
    line = line.strip()
    if not line or line.startswith("#"):
        continue
    parts = line.split("\t")
    if len(parts) == 2 and parts[0] != "wrong":
        corrections[parts[0]] = parts[1]

exact, prefixes = set(), []
for line in open(blocked_path, encoding="utf-8"):
    line = line.strip()
    if not line or line.startswith("#"):
        continue
    if line.endswith("*"):
        prefixes.append(line[:-1])
    else:
        exact.add(line)


def blocked(w):
    return w in exact or any(w.startswith(p) for p in prefixes)


word_re = re.compile(r"[^\W\d_]+")   # solo lettere, come char.IsLetter
# Nomi di repertorio di Tatoeba (Tom e Mary sono in una frase su sette): non devono diventare suggerimenti.
# Nelle frasi inglesi ci sono anche le coppie Sami e Layla, Ziri e Rima, Yanni e Skura, Mennad e Baya.
STOCK_NAMES = {"tom", "mary", "john", "boston", "alice", "maria",
               "sami", "layla", "ziri", "rima", "yanni", "skura", "mennad", "baya", "fadil", "dania"}
# Serie generate in massa ("Andiamo a costruire scuole in Bulgaria", 40.000 frasi con tutte le combinazioni).
GENERATED = re.compile(r"\ba costruire \w+ in \w+", re.IGNORECASE)
sentences = 0
bigrams, trigrams = Counter(), Counter()
with bz2.open(source, "rt", encoding="utf-8") as f:
    for line in f:
        parts = line.rstrip("\n").split("\t")
        if len(parts) < 3:
            continue
        if GENERATED.search(parts[2]):
            continue
        sentences += 1
        # Come MonKey: il contesto riparte dopo . ! ? e a capo; le virgole non lo interrompono.
        for segment in re.split(r"[.!?\n]", parts[2]):
            words = [corrections.get(w, w) for w in (m.lower() for m in word_re.findall(segment))]
            for i in range(1, len(words)):
                a, w = words[i - 1], words[i]
                if len(w) >= 2 and not blocked(w) and not blocked(a) and w not in STOCK_NAMES and a not in STOCK_NAMES:
                    bigrams[(a, w)] += 1
                    if i >= 2 and not blocked(words[i - 2]) and words[i - 2] not in STOCK_NAMES:
                        trigrams[(words[i - 2], a, w)] += 1

MIN_BIGRAM = MIN_TRIGRAM = minimum   # sotto queste soglie sono soprattutto casi isolati
kept2 = [(k, n) for k, n in bigrams.most_common() if n >= MIN_BIGRAM]
kept3 = [(k, n) for k, n in trigrams.most_common() if n >= MIN_TRIGRAM]
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("context\tword\tcount\n")
    for (a, w), n in kept2:
        f.write(f"{a}\t{w}\t{n}\n")
    for (a, b, w), n in kept3:
        f.write(f"{a} {b}\t{w}\t{n}\n")
print(f"frasi {sentences}, coppie distinte {len(bigrams)}, tenute {len(kept2)}; terne distinte {len(trigrams)}, tenute {len(kept3)}")

