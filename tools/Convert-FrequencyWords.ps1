<#
.SYNOPSIS
    Converte una lista di FrequencyWords (https://github.com/hermitdave/FrequencyWords)
    nel formato dei dizionari di MonKey.

.DESCRIPTION
    Formato di FrequencyWords: una riga per parola, "parola occorrenze" separati da spazio.

    Formato dei dizionari di MonKey (src/MonKey.Spike/Dictionaries/<lingua>.tsv):
    - testo UTF-8 senza BOM, fine riga LF;
    - TSV con riga di intestazione "word<TAB>count";
    - una parola per riga, in minuscolo, solo lettere (niente cifre, apostrofi o trattini);
    - ordinato per frequenza decrescente;
    - il nome del file è il codice di lingua BCP 47 (it, en, de, ...).

    Le forme elise ("l'", "dell'") e le parole con cifre o segni vengono scartate:
    MonKey le tratta come separatori di parola. I duplicati dopo il minuscolo si sommano.

.EXAMPLE
    .\Convert-FrequencyWords.ps1 -Source it_50k.txt -Language it
#>
param(
    [Parameter(Mandatory)] [string] $Source,
    [Parameter(Mandatory)] [ValidatePattern('^[a-z]{2,3}(-[A-Za-z0-9]+)*$')] [string] $Language,
    [string] $OutputFolder = (Join-Path $PSScriptRoot '..\src\MonKey.Spike\Dictionaries')
)

$culture = [Globalization.CultureInfo]::GetCultureInfo($Language)
$counts = [Collections.Generic.Dictionary[string, long]]::new()
$skipped = 0

foreach ($line in [IO.File]::ReadLines((Resolve-Path $Source), [Text.Encoding]::UTF8)) {
    $parts = $line.Trim() -split '\s+'
    if ($parts.Count -ne 2 -or $parts[0] -notmatch '^\p{L}+$') { $skipped++; continue }
    $word = $parts[0].ToLower($culture)
    $counts[$word] = $counts[$word] + [long]$parts[1]
}

$sorted = $counts.GetEnumerator() | Sort-Object -Property @{ Expression = 'Value'; Descending = $true }, Key
$text = [Text.StringBuilder]::new("word`tcount`n")
foreach ($entry in $sorted) { [void]$text.Append($entry.Key).Append("`t").Append($entry.Value).Append("`n") }

New-Item -ItemType Directory -Force $OutputFolder | Out-Null
$target = Join-Path (Resolve-Path $OutputFolder) "$Language.tsv"
[IO.File]::WriteAllText($target, $text.ToString(), [Text.UTF8Encoding]::new($false))
"{0}: {1:N0} parole scritte, {2:N0} righe scartate" -f $target, $counts.Count, $skipped
