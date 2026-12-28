<#
.SYNOPSIS
Scarica le voci Piper di MonKey in third_party/voices (fuori da git) e ne controlla l'impronta SHA-256.

.DESCRIPTION
Voci italiane da rhasspy/piper-voices su Hugging Face:
  - Serena high (femminile, predefinita): CC BY 4.0, dataset committa/serena-synthetic-it-27h;
  - Riccardo x_low (maschile): dataset M-AILABS (licenza tipo BSD).
Voci inglesi, stesso repository (fissato al commit 6992629, provate il 27/12/2026):
  - Cori high (femminile, inglese britannico): pubblico dominio, registrazioni LibriVox;
  - Joe medium (maschile, inglese americano): CC0.
Le impronte sono quelle dei file provati il 26/12/2026; un file diverso viene rifiutato.

.PARAMETER From
Cartella con i file già scaricati: si copiano da lì (sempre controllando l'impronta) invece di scaricarli.
#>
param([string]$From)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = Join-Path $repo 'third_party/voices'
$base = 'https://huggingface.co/rhasspy/piper-voices/resolve/main/it/it_IT'
$baseEn = 'https://huggingface.co/rhasspy/piper-voices/resolve/6992629d6fdfcf57cbf19cae34e747a532a390f6/en'

$files = @(
    @{ Name = 'it_IT-serena-high.onnx';         Path = 'serena/high';     Sha = '7462fbdf03727fb4c0c161286ad538fe6436b7e4b1c3059ef52930032475955f' }
    @{ Name = 'it_IT-serena-high.onnx.json';    Path = 'serena/high';     Sha = '60597bac737a20766591fe24d1315df9a3811dc3509e69bc394cdee19eccbae7' }
    @{ Name = 'it_IT-riccardo-x_low.onnx';      Path = 'riccardo/x_low';  Sha = '1368de15f123275a7ef951c9e5e30be0f58a032daa14a0da44037443c1d1d21b' }
    @{ Name = 'it_IT-riccardo-x_low.onnx.json'; Path = 'riccardo/x_low';  Sha = '146ab9c634afe524e9fb7530f2510df7a42fb1db56b52658ca1fb3d98001a62a' }
    @{ Name = 'en_GB-cori-high.onnx';           Url = "$baseEn/en_GB/cori/high"; Sha = '470b4dd634c98f8a4850d7626ffc3dfc90774628eeef6605a6dd8f88f30a5903' }
    @{ Name = 'en_GB-cori-high.onnx.json';      Url = "$baseEn/en_GB/cori/high"; Sha = '9e7fb5b5671612c22f3c81cbe46c1ae87b031a4632bcb509e499dad6f1e2adec' }
    @{ Name = 'en_US-joe-medium.onnx';          Url = "$baseEn/en_US/joe/medium"; Sha = 'abf4b998e34045cbd00eaf050de2de620f81ded6eb8b85a24b022a1c2b3f08d2' }
    @{ Name = 'en_US-joe-medium.onnx.json';     Url = "$baseEn/en_US/joe/medium"; Sha = '9b91a652090ffa8a49e36569afa9acc8ead2b3a22a950e8e6ca11914f3e85d56' }
)

New-Item -ItemType Directory -Force $out | Out-Null
foreach ($f in $files) {
    $target = Join-Path $out $f.Name
    if ((Test-Path $target) -and (Get-FileHash $target).Hash -eq $f.Sha) { continue }
    $temp = "$target.part"
    if ($From) { Copy-Item (Join-Path $From $f.Name) $temp -Force }
    else { Invoke-WebRequest "$(if ($f.Url) { $f.Url } else { "$base/$($f.Path)" })/$($f.Name)" -OutFile $temp }
    $hash = (Get-FileHash $temp).Hash
    if ($hash -ne $f.Sha) { Remove-Item $temp; throw "Impronta diversa per $($f.Name): $hash" }
    Move-Item $temp $target -Force
    Write-Host "ok  $($f.Name)"
}
Write-Host "Voci pronte in $out"
