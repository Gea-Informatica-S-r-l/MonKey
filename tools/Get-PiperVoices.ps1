<#
.SYNOPSIS
Scarica le voci Piper di MonKey in third_party/voices (fuori da git) e ne controlla l'impronta SHA-256.

.DESCRIPTION
Voci italiane da rhasspy/piper-voices su Hugging Face:
  - Serena high (femminile, predefinita): CC BY 4.0, dataset committa/serena-synthetic-it-27h;
  - Riccardo x_low (maschile): dataset M-AILABS (licenza tipo BSD).
Le impronte sono quelle dei file provati il 26/12/2026; un file diverso viene rifiutato.

.PARAMETER From
Cartella con i file già scaricati: si copiano da lì (sempre controllando l'impronta) invece di scaricarli.
#>
param([string]$From)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = Join-Path $repo 'third_party/voices'
$base = 'https://huggingface.co/rhasspy/piper-voices/resolve/main/it/it_IT'

$files = @(
    @{ Name = 'it_IT-serena-high.onnx';         Path = 'serena/high';     Sha = '7462fbdf03727fb4c0c161286ad538fe6436b7e4b1c3059ef52930032475955f' }
    @{ Name = 'it_IT-serena-high.onnx.json';    Path = 'serena/high';     Sha = '60597bac737a20766591fe24d1315df9a3811dc3509e69bc394cdee19eccbae7' }
    @{ Name = 'it_IT-riccardo-x_low.onnx';      Path = 'riccardo/x_low';  Sha = '1368de15f123275a7ef951c9e5e30be0f58a032daa14a0da44037443c1d1d21b' }
    @{ Name = 'it_IT-riccardo-x_low.onnx.json'; Path = 'riccardo/x_low';  Sha = '146ab9c634afe524e9fb7530f2510df7a42fb1db56b52658ca1fb3d98001a62a' }
)

New-Item -ItemType Directory -Force $out | Out-Null
foreach ($f in $files) {
    $target = Join-Path $out $f.Name
    if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq $f.Sha) { continue }
    $temp = "$target.part"
    if ($From) { Copy-Item (Join-Path $From $f.Name) $temp -Force }
    else { Invoke-WebRequest "$base/$($f.Path)/$($f.Name)" -OutFile $temp }
    $hash = (Get-FileHash $temp).Hash
    if ($hash -ne $f.Sha) { Remove-Item $temp; throw "Impronta diversa per $($f.Name): $hash" }
    Move-Item $temp $target -Force
    Write-Host "ok  $($f.Name)"
}
Write-Host "Voci pronte in $out"
