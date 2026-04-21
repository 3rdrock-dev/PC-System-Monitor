Add-Type -AssemblyName System.Drawing

$outputPath = Join-Path $PSScriptRoot 'setup-icon.ico'
$bitmap = New-Object System.Drawing.Bitmap 256, 256
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::Transparent)

$background = [System.Drawing.Color]::FromArgb(255, 24, 24, 24)
$accent = [System.Drawing.Color]::FromArgb(255, 121, 174, 255)
$warning = [System.Drawing.Color]::FromArgb(255, 227, 179, 65)
$ring = [System.Drawing.Color]::FromArgb(255, 92, 92, 92)
$white = [System.Drawing.Color]::FromArgb(255, 245, 245, 245)

$graphics.FillEllipse((New-Object System.Drawing.SolidBrush $background), 12, 12, 232, 232)
$graphics.DrawEllipse((New-Object System.Drawing.Pen $ring, 8), 12, 12, 232, 232)
$graphics.DrawArc((New-Object System.Drawing.Pen $accent, 10), 34, 34, 188, 188, 140, 120)
$graphics.DrawArc((New-Object System.Drawing.Pen $warning, 10), 34, 34, 188, 188, 5, 55)
$graphics.DrawString('PC', (New-Object System.Drawing.Font('Segoe UI', 46, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)), (New-Object System.Drawing.SolidBrush $white), 54, 72)
$graphics.DrawString('SM', (New-Object System.Drawing.Font('Segoe UI', 34, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)), (New-Object System.Drawing.SolidBrush $accent), 74, 132)

$pngStream = New-Object System.IO.MemoryStream
$bitmap.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $pngStream.ToArray()

$fileStream = [System.IO.File]::Create($outputPath)
$writer = New-Object System.IO.BinaryWriter($fileStream)
$writer.Write([UInt16]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]1)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([byte]0)
$writer.Write([UInt16]1)
$writer.Write([UInt16]32)
$writer.Write([UInt32]$pngBytes.Length)
$writer.Write([UInt32]22)
$writer.Write($pngBytes)
$writer.Dispose()
$fileStream.Dispose()
$pngStream.Dispose()
$graphics.Dispose()
$bitmap.Dispose()
