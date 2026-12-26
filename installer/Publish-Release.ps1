<#
.SYNOPSIS
Pubblica su GitHub la release della versione del .csproj, con il setup già creato da Build-Setup.ps1.

.DESCRIPTION
MonKey installato controlla l'ultima release (Update\UpdateChecker.cs): appena pubblicata, gli utenti vedono il
punto arancione su ⚙. Per questo lo script controlla prima che:
  - il setup publish\setup\MonKey-Setup-<versione>.exe esista ed sia più recente dell'ultimo commit;
  - il codice sia committato e già su origin/main (il tag v<versione> punta a quel commit);
  - la release v<versione> non esista ancora.
Poi crea tag e release (gh release create) e verifica che GitHub abbia calcolato l'impronta SHA-256 del setup:
senza, MonKey non installa l'aggiornamento.

Serve GitHub CLI (winget install GitHub.cli) con accesso al repository (gh auth login).
Prima di pubblicare: alzare <Version> nel .csproj, committare, pushare, Build-Setup.ps1 (con -Sign appena c'è il certificato).

.PARAMETER Notes
Note della release (cosa cambia), in italiano: le legge chi aggiorna.
#>
param(
    [Parameter(Mandatory)] [string]$Notes
)

$ErrorActionPreference = 'Stop'
$repoSlug = 'Gea-Informatica-S-r-l/MonKey'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\MonKey.Spike\MonKey.Spike.csproj'

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Manca GitHub CLI: winget install GitHub.cli, poi gh auth login' }
gh auth status | Out-Null
if ($LASTEXITCODE) { throw 'GitHub CLI non autenticato: gh auth login' }

$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$tag = "v$version"
$setup = Join-Path $root "publish\setup\MonKey-Setup-$version.exe"
if (-not (Test-Path $setup)) { throw "Manca ${setup}: esegui Build-Setup.ps1" }

# Il codice pubblicato deve essere quello del setup e già su GitHub.
if (git -C $root status --porcelain) { throw 'Ci sono modifiche non committate.' }
git -C $root fetch origin main --quiet
$head = git -C $root rev-parse HEAD
if ($head -ne (git -C $root rev-parse origin/main)) { throw 'HEAD non è origin/main: committa e pusha prima di pubblicare.' }
$commitTime = [DateTimeOffset]::FromUnixTimeSeconds([long](git -C $root log -1 --format=%ct)).LocalDateTime
if ((Get-Item $setup).LastWriteTime -lt $commitTime) { throw 'Il setup è più vecchio dell''ultimo commit: rifai Build-Setup.ps1.' }

gh release view $tag --repo $repoSlug 2>$null | Out-Null
if (-not $LASTEXITCODE) { throw "La release $tag esiste già: alza <Version> nel .csproj." }

$signed = (Get-AuthenticodeSignature $setup).Status -eq 'Valid'
if (-not $signed) { Write-Warning 'Il setup non è firmato (versione di prova): Windows lo segnalerà come app sconosciuta.' }

gh release create $tag $setup --repo $repoSlug --target $head --title "MonKey $version" --notes $Notes
if ($LASTEXITCODE) { throw 'Creazione della release non riuscita' }

# L'impronta che MonKey controlla prima di installare.
$asset = (gh api "repos/$repoSlug/releases/tags/$tag" | ConvertFrom-Json).assets |   # stessa API letta da MonKey
    Where-Object { $_.name -eq (Split-Path $setup -Leaf) }
$local = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
if ($asset.digest -ne "sha256:$local") { Write-Warning "Impronta su GitHub '$($asset.digest)' diversa da quella locale sha256:$local" }
else { Write-Host "Release $tag pubblicata: https://github.com/$repoSlug/releases/tag/$tag" }
