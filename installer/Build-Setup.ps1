<#
.SYNOPSIS
Crea il setup di MonKey per Windows: pubblica l'app (self-contained), la firma se richiesto, compila installer\MonKey.iss.

.DESCRIPTION
Servono:
  - le voci e espeak-ng in third_party/ (tools\Get-PiperVoices.ps1, tools\Build-EspeakNg.ps1): senza, niente setup;
  - il runtime Visual C++ di Microsoft in third_party\vcredist (tools\Get-VcRedist.ps1), che serve a ONNX Runtime;
  - Inno Setup 6.7 (winget install JRSoftware.InnoSetup);
  - per -Sign: signtool (Windows SDK) e il certificato di firma installato nell'archivio dei certificati.

Senza -Sign esce una versione di prova: non firmata e con uiAccess=false (con uiAccess=true un eseguibile
non firmato non parte). Windows SmartScreen la segnala come app sconosciuta.
Con -Sign l'eseguibile è pubblicato con uiAccess=true e firmato, poi Inno firma setup e disinstallazione.

Risultato in publish\setup\MonKey-Setup-<versione>.exe.

.PARAMETER Sign
Firma eseguibile, librerie di MonKey, setup e disinstallazione.

.PARAMETER CertThumbprint
Impronta (SHA-1) del certificato di firma nell'archivio dell'utente o del computer. Obbligatoria con -Sign.

.PARAMETER TimestampUrl
Server di marca temporale (RFC 3161) dell'autorità che ha emesso il certificato.
#>
param(
    [switch]$Sign,
    [string]$CertThumbprint,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'src\MonKey.Spike\MonKey.Spike.csproj'
$publish = Join-Path $repo 'publish\win-x64'

if ($Sign -and -not $CertThumbprint) { throw 'Con -Sign serve -CertThumbprint.' }

# Strumenti
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 non trovato: winget install JRSoftware.InnoSetup' }
if ($Sign) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    if (-not $signtool) { throw 'signtool non trovato: serve il Windows SDK.' }
}

# Il setup deve parlare: Serena ed espeak-ng sono obbligatori.
foreach ($f in 'third_party\voices\it_IT-serena-high.onnx', 'third_party\voices\it_IT-serena-high.onnx.json',
               'third_party\espeak-ng\win-x64\espeak-ng.dll', 'third_party\espeak-ng\espeak-ng-data\phondata') {
    if (-not (Test-Path (Join-Path $repo $f))) { throw "Manca ${f}: esegui tools\Get-PiperVoices.ps1 e tools\Build-EspeakNg.ps1" }
}

# Runtime Visual C++ per ONNX Runtime: il setup lo installa dove manca o è vecchio.
$vcRedist = Join-Path $repo 'third_party\vcredist\vc_redist.x64.exe'
if (-not (Test-Path $vcRedist)) { throw 'Manca third_party\vcredist\vc_redist.x64.exe: esegui tools\Get-VcRedist.ps1' }
& (Join-Path $repo 'tools\Test-VcRedist.ps1') $vcRedist

# Versione dal progetto
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'Versione non trovata nel .csproj' }

# Pubblicazione pulita
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
$uiAccess = if ($Sign) { 'true' } else { 'false' }
dotnet publish $project -p:PublishProfile=win-x64 -p:UiAccess=$uiAccess
if ($LASTEXITCODE) { throw 'dotnet publish non riuscito' }
if (-not (Test-Path (Join-Path $publish 'Voices\it_IT-serena-high.onnx'))) { throw 'Serena manca nella cartella pubblicata' }

# Firma dei file di MonKey (gli altri, .NET e ONNX Runtime, sono già firmati da Microsoft)
$signArgs = @('sign', '/sha1', $CertThumbprint, '/fd', 'sha256', '/tr', $TimestampUrl, '/td', 'sha256')
if ($Sign) {
    $own = 'MonKey.exe', 'MonKey.dll', 'espeak-ng.dll' | ForEach-Object { Join-Path $publish $_ }
    & $signtool @signArgs @own
    if ($LASTEXITCODE) { throw 'Firma non riuscita' }
}

# Setup
$isccArgs = @("/DAppVersion=$version", "/DPublishDir=$publish", "/DVCRedist=$vcRedist")
if ($Sign) {
    $isccArgs += '/DSign'
    $isccArgs += "/Smonkey=`"$signtool`" $($signArgs -join ' ') `$f"
}
& $iscc @isccArgs (Join-Path $PSScriptRoot 'MonKey.iss')
if ($LASTEXITCODE) { throw 'Compilazione del setup non riuscita' }

$setup = Join-Path $repo "publish\setup\MonKey-Setup-$version.exe"
$kind = if ($Sign) { 'firmato' } else { 'di prova, non firmato' }
Write-Host "Setup ($kind): $setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB)"
