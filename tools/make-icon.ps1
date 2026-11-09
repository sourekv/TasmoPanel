# Generates src/TasmoPanel/Assets/app.ico (multi-size, PNG-compressed entries).
# Run with PowerShell 7 on Windows:  pwsh tools/make-icon.ps1
Add-Type -AssemblyName System.Drawing

$assets = Join-Path $PSScriptRoot '..\src\TasmoPanel\Assets'
New-Item -ItemType Directory -Force $assets | Out-Null
$out = Join-Path (Resolve-Path $assets).Path 'app.ico'
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-IconPng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Background: dark rounded square
    $m = [Math]::Max(1, $s * 0.06)
    $body = New-RoundedRect $m $m ($s - 2 * $m) ($s - 2 * $m) ($s * 0.2)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF 0, $s), ([System.Drawing.Color]::FromArgb(56, 59, 66)), ([System.Drawing.Color]::FromArgb(26, 27, 30))
    $g.FillPath($grad, $body)

    # Amber power symbol: open ring + vertical bar
    $amber = [System.Drawing.Color]::FromArgb(242, 169, 59)
    $pen = New-Object System.Drawing.Pen $amber, ([Math]::Max(1.5, $s * 0.09))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $r = $s * 0.25; $cx = $s / 2; $cy = $s * 0.54
    $g.DrawArc($pen, $cx - $r, $cy - $r, 2 * $r, 2 * $r, -55, 290)
    $g.DrawLine($pen, $cx, $s * 0.22, $cx, $s * 0.50)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    return , $ms.ToArray()
}

$images = foreach ($s in $sizes) { , (New-IconPng $s) }

$fs = [System.IO.File]::Create($out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $dim = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($img in $images) { $w.Write($img) }
$w.Close()
Write-Host "Wrote $out"
