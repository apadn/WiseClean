Add-Type -AssemblyName System.Drawing

function New-IconPng([int]$size, [string]$file) {
    $bmp = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [double]$size * 0.05
    $w = [double]$size - $pad * 2
    $rect = [System.Drawing.RectangleF]::new([float]$pad, [float]$pad, [float]$w, [float]$w)
    $r = [double]$size * 0.24
    $d = $r * 2

    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc([float]$rect.X, [float]$rect.Y, [float]$d, [float]$d, 180, 90)
    $path.AddArc([float]($rect.Right - $d), [float]$rect.Y, [float]$d, [float]$d, 270, 90)
    $path.AddArc([float]($rect.Right - $d), [float]($rect.Bottom - $d), [float]$d, [float]$d, 0, 90)
    $path.AddArc([float]$rect.X, [float]($rect.Bottom - $d), [float]$d, [float]$d, 90, 90)
    $path.CloseFigure()

    $c1 = [System.Drawing.Color]::FromArgb(255, 52, 224, 140)
    $c2 = [System.Drawing.Color]::FromArgb(255, 15, 150, 126)
    $brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, $c1, $c2, [single]45)
    $g.FillPath($brush, $path)

    $hl = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(30, 255, 255, 255))
    $g.FillPath($hl, $path)

    $cx = [double]$size / 2.0
    $cy = [double]$size / 2.0
    $outer = [double]$size * 0.315
    $inner = [double]$size * 0.085
    $pts = New-Object 'System.Drawing.PointF[]' 8
    for ($i = 0; $i -lt 8; $i++) {
        $ang = (-90 + $i * 45) * [Math]::PI / 180
        if ($i % 2 -eq 0) { $rr = $outer } else { $rr = $inner }
        $px = $cx + [Math]::Cos($ang) * $rr
        $py = $cy + [Math]::Sin($ang) * $rr
        $pts[$i] = [System.Drawing.PointF]::new([float]$px, [float]$py)
    }
    $star = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $star.AddPolygon($pts)
    $white = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(250, 255, 255, 255))
    $g.FillPath($white, $star)

    $dotSize = [double]$size * 0.10
    $dotBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(200, 255, 255, 255))
    $g.FillEllipse($dotBrush, [float]($rect.Right - $dotSize * 1.9), [float]($rect.Y + $dotSize * 0.9), [float]$dotSize, [float]$dotSize)

    $g.Dispose()
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

$tmp = Join-Path $env:TEMP ("wiseclean_icon_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pairs = @()
foreach ($s in $sizes) {
    $f = Join-Path $tmp ("i" + $s + ".png")
    New-IconPng $s $f
    $bytes = [System.IO.File]::ReadAllBytes($f)
    $pairs += , @{ Size = $s; Data = $bytes }
}

$out = [System.IO.MemoryStream]::new()
$bw = [System.IO.BinaryWriter]::new($out)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$pairs.Count)

$offset = 6 + 16 * $pairs.Count
foreach ($p in $pairs) {
    $s = $p.Size
    $data = $p.Data
    if ($s -ge 256) { $bw.Write([byte]0); $bw.Write([byte]0) }
    else { $bw.Write([byte]$s); $bw.Write([byte]$s) }
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $data.Length
}
foreach ($p in $pairs) { $bw.Write($p.Data) }
$bw.Flush()

$target = Join-Path $PSScriptRoot "app.ico"
[System.IO.File]::WriteAllBytes($target, $out.ToArray())
$bw.Dispose()
Remove-Item -Recurse -Force $tmp
Write-Host ("icon written: {0} ({1} bytes)" -f $target, (Get-Item $target).Length)
