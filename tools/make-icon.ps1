# Generates assets/fresco.ico and assets/fresco.png (256 px, for the README) with WPF.
# Only needed if you want to change the logo; the generated files are committed.
# The geometry is drawn on a 100 x 100 canvas and matches the logo in src/ui/MainWindow.xaml.
param([string]$PreviewDir)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase

$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'assets'
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

# --- Logo geometry (keep in sync with MainWindow.xaml) ---
$leafGeo = 'M 22,78 C 13.3,51.9 39.4,25.8 80,20 C 74.2,60.6 48.1,86.7 22,78 Z'
$veinGeo = 'M 27,73 C 39,61 50,50 63,37'
$stemGeo = 'M 23,77 L 15,85'

function Brush([string]$hex) { [Windows.Media.SolidColorBrush][Windows.Media.ColorConverter]::ConvertFromString($hex) }

function New-Logo([int]$size) {
    $dv = New-Object Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $dc.PushTransform((New-Object Windows.Media.ScaleTransform ($size / 100.0), ($size / 100.0)))

    # Matte dark tile with a faint top light and a hairline edge
    $tile = New-Object Windows.Media.LinearGradientBrush ([Windows.Media.Color]::FromRgb(0x2A, 0x2A, 0x30)), ([Windows.Media.Color]::FromRgb(0x17, 0x17, 0x1A)), 90
    $edge = New-Object Windows.Media.Pen (Brush '#3A3A42'), ([Math]::Max(1.2, 100.0 / $size))
    $dc.DrawRoundedRectangle($tile, $edge, (New-Object Windows.Rect 1, 1, 98, 98), 23, 23)

    # Sage leaf with a short stem, lighter towards the tip
    $stem = New-Object Windows.Media.Pen (Brush '#7EA691'), ([Math]::Max(5, 100.0 / $size))
    $stem.StartLineCap = 'Round'; $stem.EndLineCap = 'Round'
    $dc.DrawGeometry($null, $stem, [Windows.Media.Geometry]::Parse($stemGeo))
    $leafFill = New-Object Windows.Media.LinearGradientBrush ([Windows.Media.Color]::FromRgb(0x7E, 0xA6, 0x91)), ([Windows.Media.Color]::FromRgb(0xB8, 0xD8, 0xC5)), (New-Object Windows.Point 0, 1), (New-Object Windows.Point 1, 0)
    $dc.DrawGeometry($leafFill, $null, [Windows.Media.Geometry]::Parse($leafGeo))

    # Central vein, cut out in the tile colour (dropped at tiny sizes, where it would split the leaf)
    if ($size -lt 20) { $dc.Pop(); $dc.Close(); return Save-Visual $dv $size }
    $vein = New-Object Windows.Media.Pen (Brush '#1C1C20'), ([Math]::Max(4, 110.0 / $size))
    $vein.StartLineCap = 'Round'; $vein.EndLineCap = 'Round'
    $dc.DrawGeometry($null, $vein, [Windows.Media.Geometry]::Parse($veinGeo))

    $dc.Pop()
    $dc.Close()
    return Save-Visual $dv $size
}

function Save-Visual($dv, [int]$size) {
    $rtb = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object IO.MemoryStream
    $enc.Save($ms)
    return ,$ms.ToArray()
}

$pngs = foreach ($s in $sizes) {
    $bytes = New-Logo $s
    if ($s -eq 256) { [IO.File]::WriteAllBytes((Join-Path $assets 'fresco.png'), $bytes) }
    if ($PreviewDir) { [IO.File]::WriteAllBytes((Join-Path $PreviewDir "logo-$s.png"), $bytes) }
    ,$bytes
}

# ICO container with PNG-compressed entries
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[IO.File]::WriteAllBytes((Join-Path $assets 'fresco.ico'), $out.ToArray())
Write-Host "Wrote assets\fresco.ico and assets\fresco.png"
