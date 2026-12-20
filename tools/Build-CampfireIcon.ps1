# Convert the first frame of the Minecraft Wiki lit campfire GIF to a Windows icon.
# Pass -Preview to compare taskbar and Explorer sizes on light and dark surfaces.
param([switch] $Preview)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $PSScriptRoot

$cache = [IO.Directory]::CreateDirectory((Join-Path $env:LOCALAPPDATA 'CozyCraftBuild\dependencies')).FullName
$file = Join-Path $cache 'Campfire-JE2-BE2.gif'
$url = 'https://minecraft.wiki/images/Campfire_%28S%29_JE2_BE2.gif'
if (-not (Test-Path -LiteralPath $file)) {
    Invoke-WebRequest -Uri $url -UserAgent 'CozyCraftSetup/0.3.0 (private Windows installer icon)' -OutFile $file
}
if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne 'D669E2F8A3CF85149C83A535E6EAB6E55E8B85D0B2CC94331A1287A45C58873C') {
    throw 'The campfire image has changed. Check the original Minecraft Wiki file before updating.'
}
$sprite = [Drawing.Image]::FromFile($file)
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = [ordered]@{}
foreach ($size in $sizes) {
    $image = [Drawing.Bitmap]::new($size, $size)
    $graphics = [Drawing.Graphics]::FromImage($image)
    $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::Half
    $graphics.DrawImage($sprite, 0, 0, $size, $size)
    $graphics.Dispose()
    $stream = [IO.MemoryStream]::new()
    $image.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $frames.Add($size, $stream.ToArray())
    $stream.Dispose()
    $image.Dispose()
}
$sprite.Dispose()

# ICO directory followed by one lossless, transparent PNG per Windows display size.
$ico = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($ico)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($size in $sizes) {
    $entry = $frames[[object]$size]
    $writer.Write([byte]($size % 256))
    $writer.Write([byte]($size % 256))
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$entry.Length)
    $writer.Write([uint32]$offset)
    $offset += $entry.Length
}
foreach ($frame in $frames.Values) { $writer.Write([byte[]]$frame) }
$path = Join-Path $root 'src/CozyCraft.Setup/Hearth.ico'
[IO.File]::WriteAllBytes($path, $ico.ToArray())
$writer.Dispose()
$ico.Dispose()

# Decode each actual frame using WPF. Drawing.Icon(path, 256, 256) can select
# 128 px because the ICO directory uses a zero byte to represent 256.
Add-Type -AssemblyName PresentationCore
$inputStream = [IO.File]::OpenRead($path)
try {
    $icons = [Windows.Media.Imaging.IconBitmapDecoder]::new($inputStream,
        [Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,
        [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
} finally { $inputStream.Dispose() }
if ($icons.Frames.Count -ne $sizes.Count) { throw 'Incorrect frame count.' }
foreach ($size in $sizes) {
    $found = @($icons.Frames | Where-Object { $_.PixelWidth -eq $size -and $_.PixelHeight -eq $size })
    if ($found.Count -ne 1 -or $found[0].Format.BitsPerPixel -ne 32) {
        throw "Expected one 32-bit image at $size px."
    }
}

if ($Preview) {
    $positions = @{
        256 = 14,24; 128 = 285,14; 96 = 285,155; 64 = 397,155; 48 = 397,233
        40 = 425,14; 32 = 425,66; 24 = 425,110; 20 = 289,266; 16 = 330,266
    }
    $visual = [Windows.Media.DrawingVisual]::new()
    $g = $visual.RenderOpen()
    try {
        foreach ($base in 0, 480) {
            $color = if ($base -eq 0) { '#FAF9F4' } else { '#143A36' }
            $brush = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($color))
            $g.DrawRectangle($brush, $null, [Windows.Rect]::new($base, 0, 480, 304))
            foreach ($icon in $icons.Frames) {
                $size = $icon.PixelWidth
                $x, $y = $positions[$size]
                $g.DrawImage($icon, [Windows.Rect]::new(($base + $x), $y, $size, $size))
            }
        }
    } finally { $g.Close() }
    $sheet = [Windows.Media.Imaging.RenderTargetBitmap]::new(960,304,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $sheet.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($sheet))
    $previewDir = [IO.Directory]::CreateDirectory((Join-Path $root 'artifacts'))
    $output = [IO.File]::Create((Join-Path $previewDir.FullName 'Hearth-preview.png'))
    try { $encoder.Save($output) } finally { $output.Dispose() }
}
