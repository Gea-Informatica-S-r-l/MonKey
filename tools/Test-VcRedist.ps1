<#
.SYNOPSIS
Controlla che un vc_redist.x64.exe sia firmato da Microsoft e almeno della versione 14.40 (richiesta da ONNX Runtime).
Usato da Get-VcRedist.ps1 e da installer\Build-Setup.ps1; se qualcosa non va, si ferma con un errore.
#>
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
$sig = Get-AuthenticodeSignature $Path
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') {
    throw "$Path non ha una firma valida di Microsoft ($($sig.Status), $($sig.SignerCertificate.Subject))"
}
$version = [version](Get-Item $Path).VersionInfo.ProductVersion
if ($version -lt [version]'14.40') { throw "$Path è la versione ${version}: serve almeno la 14.40" }
