Add-Type -AssemblyName System.Drawing

$sizes = @(16, 32, 48, 256)
$streams = New-Object System.Collections.Generic.List[byte[]]

foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [Math]::Max(1, [int]($s * 0.06))
    $w = $s - $pad * 2
    $r = [Math]::Max(2, [int]($s * 0.22))

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($pad, $pad, $r * 2, $r * 2, 180, 90)
    $path.AddArc($pad + $w - $r * 2, $pad, $r * 2, $r * 2, 270, 90)
    $path.AddArc($pad + $w - $r * 2, $pad + $w - $r * 2, $r * 2, $r * 2, 0, 90)
    $path.AddArc($pad, $pad + $w - $r * 2, $r * 2, $r * 2, 90, 90)
    $path.CloseFigure()

    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(14, 14, 17))
    $g.FillPath($bgBrush, $path)

    $penW = [Math]::Max(1.0, $s / 24.0)
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(48, 48, 58), $penW)
    $g.DrawPath($borderPen, $path)

    $innerPad = [Math]::Max(3, [int]($s * 0.22))
    $gap = [Math]::Max(2, [int]($s * 0.08))
    $tile = [int](($s - $innerPad * 2 - $gap) / 2)

    if ($tile -ge 2) {
        $darkTile = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(34, 34, 42))
        $accentTile = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(243, 166, 200))

        $x1 = $innerPad
        $y1 = $innerPad
        $x2 = $innerPad + $tile + $gap
        $y2 = $innerPad + $tile + $gap

        $g.FillRectangle($darkTile, $x1, $y1, $tile, $tile)
        $g.FillRectangle($accentTile, $x2, $y1, $tile, $tile)
        $g.FillRectangle($darkTile, $x1, $y2, $tile, $tile)
        $g.FillRectangle($darkTile, $x2, $y2, $tile, $tile)

        $darkTile.Dispose()
        $accentTile.Dispose()
    }

    $bgBrush.Dispose()
    $borderPen.Dispose()
    $path.Dispose()
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $streams.Add($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$fs = [System.IO.File]::Create("Blocks.ico")
$bw = New-Object System.IO.BinaryWriter($fs)

$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $data = $streams[$i]
    $b = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $bw.Write($b)
    $bw.Write($b)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($data in $streams) {
    $bw.Write($data)
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
