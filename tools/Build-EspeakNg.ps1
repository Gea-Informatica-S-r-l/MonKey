<#
.SYNOPSIS
Compila espeak-ng per Windows x64 e mette libreria e dati in third_party/espeak-ng (fuori da git).

.DESCRIPTION
MonKey usa espeak-ng per trasformare il testo in fonemi prima della voce Piper. Serve la funzione
espeak_TextToPhonemesWithTerminator, che non c'è nella versione ufficiale 1.52.0: si compila quindi lo stesso
commit che usa Piper (piper1-gpl, CMakeLists.txt), con le stesse opzioni, ma come libreria condivisa e con
il runtime C incluso (niente Visual C++ Redistributable da installare).

Risultato:
  third_party/espeak-ng/win-x64/espeak-ng.dll
  third_party/espeak-ng/espeak-ng-data/

Serve Visual Studio (o Build Tools) con il carico di lavoro C++ e i suoi strumenti CMake.

.PARAMETER SourceZip
Archivio zip dei sorgenti già scaricato; se manca, si scarica da GitHub (codeload) al commit indicato.

.EXAMPLE
pwsh tools/Build-EspeakNg.ps1
#>
param(
    [string]$Commit = '724808c5a83f9ef95fdd0db886ba7ba537ff224a',   # lo stesso di Piper 1.9.x (2026-04-06)
    [string]$SourceZip
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = Join-Path $repo 'third_party/espeak-ng'
$work = Join-Path ([IO.Path]::GetTempPath()) "MonKey-espeak-ng-$($Commit.Substring(0, 7))"

# Visual Studio con il compilatore C++ x64
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Serve Visual Studio o Build Tools con il carico di lavoro C++.' }
$cmakeDir = Join-Path $vs 'Common7/IDE/CommonExtensions/Microsoft/CMake'
if (-not (Test-Path (Join-Path $cmakeDir 'CMake/bin/cmake.exe'))) { throw "CMake di Visual Studio non trovato in $cmakeDir" }

# Sorgenti
New-Item -ItemType Directory -Force $work | Out-Null
if (-not $SourceZip) {
    $SourceZip = Join-Path $work 'espeak-ng.zip'
    if (-not (Test-Path $SourceZip)) {
        Invoke-WebRequest "https://codeload.github.com/espeak-ng/espeak-ng/zip/$Commit" -OutFile $SourceZip
    }
}
$src = Join-Path $work "espeak-ng-$Commit"
if (-not (Test-Path $src)) { Expand-Archive $SourceZip -DestinationPath $work }

# Compilazione: opzioni di Piper, più libreria condivisa e runtime C statico (/MT).
$build = Join-Path $work 'build'
$install = Join-Path $work 'install'
$cmd = Join-Path $work 'build.cmd'
@"
@echo off
call "$vs\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
set PATH=$cmakeDir\CMake\bin;$cmakeDir\Ninja;%PATH%
cmake -S "$src" -B "$build" -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX="$install" ^
  -DBUILD_SHARED_LIBS=ON -DENABLE_TESTS=OFF -DESPEAK_COMPAT=OFF ^
  -DUSE_ASYNC=OFF -DUSE_MBROLA=OFF -DUSE_LIBSONIC=OFF -DUSE_LIBPCAUDIO=OFF -DUSE_KLATT=OFF -DUSE_SPEECHPLAYER=OFF ^
  -DCMAKE_POLICY_DEFAULT_CMP0091=NEW -DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded ^
  "-DCMAKE_C_FLAGS=-DN_PATH_HOME=4096" "-DCMAKE_CXX_FLAGS=-DN_PATH_HOME=4096" || exit /b 1
cmake --build "$build" || exit /b 1
cmake --install "$build" || exit /b 1
"@ | Set-Content -Encoding ascii $cmd
cmd /c "`"$cmd`""
if ($LASTEXITCODE -ne 0) { throw "Compilazione di espeak-ng non riuscita ($LASTEXITCODE)" }

# Copia in third_party
New-Item -ItemType Directory -Force (Join-Path $out 'win-x64') | Out-Null
Copy-Item (Join-Path $install 'bin/espeak-ng.dll') (Join-Path $out 'win-x64') -Force
$data = Join-Path $out 'espeak-ng-data'
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
Copy-Item (Join-Path $install 'share/espeak-ng-data') $data -Recurse
Write-Host "espeak-ng ($($Commit.Substring(0, 7))) pronto in $out"
