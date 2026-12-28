<#
.SYNOPSIS
Scarica il runtime Visual C++ di Microsoft (vc_redist.x64.exe) in third_party\vcredist, per il setup.

.DESCRIPTION
ONNX Runtime, che fa girare le voci Piper, usa MSVCP140.dll e VCRUNTIME140.dll (con le varianti _1) in versione
almeno 14.40. Su un PC senza il runtime Visual C++, o con uno più vecchio, la voce Piper non parte.
Il setup include questo pacchetto e lo installa in silenzio solo dove serve (installer\MonKey.iss, VCRedistNeeded).

Le copie app-local delle DLL non vanno bene: quelle distribuibili di Visual Studio 2019 sono 14.29, e Windows userebbe
quelle della cartella di MonKey anche dove il sistema ne ha di più nuove.

Il link di Microsoft punta sempre all'ultima versione, quindi non c'è un'impronta fissa: si controllano la firma
Authenticode di Microsoft e la versione.
#>
param([switch]$Force)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$dir = Join-Path $repo 'third_party\vcredist'
$file = Join-Path $dir 'vc_redist.x64.exe'
$url = 'https://aka.ms/vc14/vc_redist.x64.exe'

if ((Test-Path $file) -and -not $Force) {
    Write-Host "C'è già: $file ($((Get-Item $file).VersionInfo.ProductVersion)). -Force per riscaricarlo."
    exit
}
New-Item -ItemType Directory $dir -Force | Out-Null
$tmp = "$file.download"
Invoke-WebRequest $url -OutFile $tmp -UseBasicParsing

& (Join-Path $PSScriptRoot 'Test-VcRedist.ps1') $tmp
Move-Item $tmp $file -Force
Write-Host "Scaricato: $file ($((Get-Item $file).VersionInfo.ProductVersion))"
