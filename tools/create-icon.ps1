# Draws the app icon: a white sheet with an amount on a blue background.
param([string]$Path = "$PSScriptRoot\..\src\EInvoice.Desktop\app.ico")

Add-Type -AssemblyName System.Drawing

$sizes = 16, 24, 32, 48, 64, 256
$blue = [Drawing.ColorTranslator]::FromHtml('#2456B8')
$gray = [Drawing.ColorTranslator]::FromHtml('#A9B8D6')

function New-RoundedRectangle($x, $y, $width, $height, $radius) {
    $diameter = 2 * $radius
    $shape = New-Object Drawing.Drawing2D.GraphicsPath
    $shape.AddArc($x, $y, $diameter, $diameter, 180, 90)
    $shape.AddArc($x + $width - $diameter, $y, $diameter, $diameter, 270, 90)
    $shape.AddArc($x + $width - $diameter, $y + $height - $diameter, $diameter, $diameter, 0, 90)
    $shape.AddArc($x, $y + $height - $diameter, $diameter, $diameter, 90, 90)
    $shape.CloseFigure()
    return , $shape
}

function New-IconImage([int]$size) {
    $bitmap = New-Object Drawing.Bitmap $size, $size
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.ScaleTransform($size / 64, $size / 64)
    $blueBrush = New-Object Drawing.SolidBrush $blue
    $grayBrush = New-Object Drawing.SolidBrush $gray

    $graphics.FillPath($blueBrush, (New-RoundedRectangle 2 2 60 60 14))
    $graphics.FillPath([Drawing.Brushes]::White, (New-RoundedRectangle 18 12 28 40 3))
    $graphics.FillRectangle($grayBrush, 23, 20, 12, 3)
    $graphics.FillRectangle($grayBrush, 23, 27, 18, 3)
    $graphics.FillRectangle($blueBrush, 30, 41, 11, 5)

    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    return , $stream.ToArray()
}

$images = foreach ($size in $sizes) { , (New-IconImage $size) }

# ICO container: header, one directory entry of 16 bytes per image, then the PNG data
$file = [IO.File]::Create($Path)
$writer = New-Object IO.BinaryWriter $file
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $size = [byte]($sizes[$i] % 256) # 0 stands for 256
    $writer.Write($size)
    $writer.Write($size)
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$images[$i].Length)
    $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write([byte[]]$image) }
$writer.Close()
