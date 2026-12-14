$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)
$frames = foreach ($size in $sizes) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $background = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml('#2453B8'))
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 4.5)
    $shape = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $buffer = [System.IO.MemoryStream]::new()
    try {
        $g.SmoothingMode = 'AntiAlias'
        $g.ScaleTransform($size / 64.0, $size / 64.0)
        $shape.AddArc(1, 1, 26, 26, 180, 90)
        $shape.AddArc(37, 1, 26, 26, 270, 90)
        $shape.AddArc(37, 37, 26, 26, 0, 90)
        $shape.AddArc(1, 37, 26, 26, 90, 90)
        $shape.CloseFigure()
        $g.FillPath($background, $shape)
        $pen.StartCap = $pen.EndCap = 'Round'
        $pen.LineJoin = 'Round'
        $g.DrawLines($pen, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(8,42),[System.Drawing.PointF]::new(8,22),[System.Drawing.PointF]::new(14,32),[System.Drawing.PointF]::new(20,22),[System.Drawing.PointF]::new(20,42)))
        $g.DrawLine($pen, 27, 22, 27, 42)
        $g.DrawLine($pen, 38, 22, 27, 34)
        $g.DrawLine($pen, 32, 30, 39, 42)
        $g.DrawLines($pen, [System.Drawing.PointF[]]@([System.Drawing.PointF]::new(44,42),[System.Drawing.PointF]::new(50,22),[System.Drawing.PointF]::new(57,42)))
        $g.DrawLine($pen, 47, 35, 54, 35)
        $bitmap.Save($buffer, [System.Drawing.Imaging.ImageFormat]::Png)
        [pscustomobject]@{ Size = $size; Data = $buffer.ToArray() }
    }
    finally { $buffer.Dispose(); $shape.Dispose(); $pen.Dispose(); $background.Dispose(); $g.Dispose(); $bitmap.Dispose() }
}
$target = Join-Path $PSScriptRoot '..\src\RdpYoneticisi\MkaRdp.ico'
$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create($target))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $side = [byte]($frame.Size % 256)
        $writer.Write($side)
        $writer.Write($side)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Data.Length)
        $writer.Write([uint32]$offset)
        $offset += $frame.Data.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Data) }
}
finally { $writer.Dispose() }
