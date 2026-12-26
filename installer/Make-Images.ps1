<#
.SYNOPSIS
Genera dall'immagine della scimmietta (img/Logo.png) l'icona di MonKey e le immagini del setup.

.DESCRIPTION
- src/MonKey.Spike/MonKey.ico: icona dell'eseguibile, del setup e dei collegamenti (16–256 px, PNG dentro l'ICO);
- installer/WizardImage.png: striscia arancione a sinistra delle pagine di benvenuto e di fine;
- installer/WizardSmallImage.png: scimmietta in alto a destra nelle altre pagine.
I file generati stanno in git: lo script serve solo se cambia il logo.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repo = Split-Path $PSScriptRoot -Parent
$logo = [System.Drawing.Image]::FromFile((Join-Path $repo 'img/Logo.png'))
$orange = [System.Drawing.ColorTranslator]::FromHtml('#E07B24')

# Disegna il logo centrato in un riquadro w × h, con margine (frazione) e sfondo facoltativo.
function New-Picture([int]$w, [int]$h, [double]$margin, $background) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.SmoothingMode = 'HighQuality'; $g.PixelOffsetMode = 'HighQuality'
    if ($background) { $g.Clear($background) } else { $g.Clear([System.Drawing.Color]::Transparent) }
    $scale = [Math]::Min($w * (1 - 2 * $margin) / $logo.Width, $h * (1 - 2 * $margin) / $logo.Height)
    $lw = $logo.Width * $scale; $lh = $logo.Height * $scale
    $g.DrawImage($logo, [single](($w - $lw) / 2), [single](($h - $lh) / 2), [single]$lw, [single]$lh)
    $g.Dispose()
    $bmp
}

# Icona: un PNG per misura dentro un file ICO.
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-Picture $s $s 0.02 $null
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    , $ms.ToArray()
}
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$d.Length); $bw.Write([uint32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
[IO.File]::WriteAllBytes((Join-Path $repo 'src/MonKey.Spike/MonKey.ico'), $ico.ToArray())

# Immagini del setup, al doppio della misura di base di Inno Setup (164 × 314 e 55 × 55) per gli schermi ad alta densità.
$big = New-Picture 328 628 0.12 $orange
$big.Save((Join-Path $PSScriptRoot 'WizardImage.png'), [System.Drawing.Imaging.ImageFormat]::Png); $big.Dispose()
$small = New-Picture 110 110 0.04 $null
$small.Save((Join-Path $PSScriptRoot 'WizardSmallImage.png'), [System.Drawing.Imaging.ImageFormat]::Png); $small.Dispose()
$logo.Dispose()
Write-Host 'Icona e immagini del setup generate.'
