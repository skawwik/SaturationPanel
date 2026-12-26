$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$size = 256
$bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

function New-RoundPath([System.Drawing.RectangleF]$r, [float]$radius) {
  $p = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = $radius * 2
  $p.AddArc($r.X, $r.Y, $d, $d, 180, 90)
  $p.AddArc($r.Right - $d, $r.Y, $d, $d, 270, 90)
  $p.AddArc($r.Right - $d, $r.Bottom - $d, $d, $d, 0, 90)
  $p.AddArc($r.X, $r.Bottom - $d, $d, $d, 90, 90)
  $p.CloseFigure()
  return $p
}

# Dark rounded tile
$tile = New-Object System.Drawing.RectangleF(10, 10, 236, 236)
$tilePath = New-RoundPath $tile 52
$bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($tile, [System.Drawing.Color]::FromArgb(255, 38, 45, 74), [System.Drawing.Color]::FromArgb(255, 15, 18, 31), 90)
$g.FillPath($bgBrush, $tilePath)
$borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(130, 255, 255, 255), 3)
$g.DrawPath($borderPen, $tilePath)

# Outer circle: left half desaturated, right half vivid
$circleRect = New-Object System.Drawing.RectangleF(54, 54, 148, 148)
$clipPath = New-Object System.Drawing.Drawing2D.GraphicsPath
$clipPath.AddEllipse($circleRect)

$state = $g.Save()
$g.SetClip($clipPath)

# left half (grayscale)
$grayRect = New-Object System.Drawing.RectangleF(54, 40, 74, 180)
$grayBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($grayRect, [System.Drawing.Color]::FromArgb(255, 188, 194, 212), [System.Drawing.Color]::FromArgb(255, 74, 80, 102), 90)
$g.FillRectangle($grayBrush, 40, 40, 88, 180)

# right half (vivid gradient)
$vividRect = New-Object System.Drawing.RectangleF(128, 40, 100, 180)
$vividBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($vividRect, [System.Drawing.Color]::White, [System.Drawing.Color]::White, 90)
$cb = New-Object System.Drawing.Drawing2D.ColorBlend
$cb.Positions = [single[]]@(0.0, 0.22, 0.45, 0.68, 0.86, 1.0)
$cb.Colors = [System.Drawing.Color[]]@(
  [System.Drawing.Color]::FromArgb(255, 255, 196, 64),
  [System.Drawing.Color]::FromArgb(255, 255, 112, 72),
  [System.Drawing.Color]::FromArgb(255, 255, 62, 150),
  [System.Drawing.Color]::FromArgb(255, 190, 84, 255),
  [System.Drawing.Color]::FromArgb(255, 82, 140, 255),
  [System.Drawing.Color]::FromArgb(255, 64, 224, 255)
)
$vividBrush.InterpolationColors = $cb
$g.FillRectangle($vividBrush, 128, 40, 100, 180)

# soft highlight
$hlRect = New-Object System.Drawing.RectangleF(70, 58, 120, 64)
$hlBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($hlRect, [System.Drawing.Color]::FromArgb(70, 255, 255, 255), [System.Drawing.Color]::FromArgb(0, 255, 255, 255), 90)
$g.FillEllipse($hlBrush, $hlRect)

$g.Restore($state)

# Circle ring
$ringPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(240, 255, 255, 255), 8)
$g.DrawEllipse($ringPen, $circleRect)

# Divider line inside ring
$divPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 255, 255, 255), 5)
$g.DrawLine($divPen, 128, 56, 128, 200)

$g.Dispose()

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$pngPath = Join-Path $dir 'app_icon.png'
$icoPath = Join-Path $dir 'app.ico'
$bmp.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

# Build ICO from 256x256 PNG (byte 0 = 256)
$png = [System.IO.File]::ReadAllBytes($pngPath)
$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter($ms)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]1)
$bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
$bw.Write([uint16]1)
$bw.Write([uint16]32)
$bw.Write([uint32]$png.Length)
$bw.Write([uint32]22)
$bw.Write($png)
$bw.Flush()
[System.IO.File]::WriteAllBytes($icoPath, $ms.ToArray())
$bw.Dispose(); $ms.Dispose()
Write-Output ("icon created: " + $icoPath + " (" + (Get-Item $icoPath).Length + " bytes)")
