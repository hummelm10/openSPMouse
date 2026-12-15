# Draws original mouse and 90-degree view-roll LCD icons at 96x96.
# PNG artwork is dedicated under CC0-1.0 to the extent rights are held.
# This editable generator is GPL-3.0-only; no vendor art is used.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-Pen([string]$hex, [single]$width) {
    $pen = [System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml($hex), $width)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    return $pen
}

function New-Brush([string]$hex) {
    return [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($hex))
}

function Draw-Mouse([System.Drawing.Graphics]$graphics, [string]$kind) {
    $outline = New-Pen '#F4F9FF' 5
    $divider = New-Pen '#A6C3DA' 3
    $tealFill = New-Brush '#1CC7BB'
    $amber = New-Pen '#FFAF32' 6
    $navyFill = New-Brush '#274C77'
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $path.AddArc(22, 8, 52, 54, 180, 180)
        $path.AddLine(74, 35, 74, 64)
        $path.AddArc(22, 38, 52, 52, 0, 180)
        $path.AddLine(22, 64, 22, 35)
        $path.CloseFigure()
        $graphics.FillPath($navyFill, $path)
        if ($kind -eq 'left') { $graphics.FillRectangle($tealFill, 27, 30, 18, 17) }
        if ($kind -eq 'right') { $graphics.FillRectangle($tealFill, 51, 30, 18, 17) }
        if ($kind -in @('middle','up','down')) { $graphics.FillEllipse($tealFill, 43, 24, 10, 19) }
        $graphics.DrawPath($outline, $path)
        $graphics.DrawLine($divider, 25, 49, 71, 49)
        $graphics.DrawLine($divider, 48, 14, 48, 48)
        if ($kind -in @('up','down')) {
            $graphics.DrawLine($amber, 82, 67, 82, 36)
            if ($kind -eq 'up') {
                $graphics.DrawLine($amber, 71, 47, 82, 35)
                $graphics.DrawLine($amber, 93, 47, 82, 35)
            } else {
                $graphics.DrawLine($amber, 71, 57, 82, 69)
                $graphics.DrawLine($amber, 93, 57, 82, 69)
            }
        }
    } finally {
        $outline.Dispose(); $divider.Dispose(); $tealFill.Dispose()
        $amber.Dispose(); $navyFill.Dispose(); $path.Dispose()
    }
}

function Draw-Roll([System.Drawing.Graphics]$graphics, [bool]$clockwise) {
    $ring = New-Pen '#1CC7BB' 8
    $arrow = New-Pen '#FFAF32' 7
    $white = New-Brush '#F4F9FF'
    $font = [System.Drawing.Font]::new('Segoe UI', 29, [System.Drawing.FontStyle]::Bold,
        [System.Drawing.GraphicsUnit]::Pixel)
    $format = [System.Drawing.StringFormat]::new()
    try {
        $graphics.DrawArc($ring, 15, 15, 66, 66, 90, $(if ($clockwise) { 270 } else { -270 }))
        if ($clockwise) {
            $graphics.DrawLine($arrow, 68, 35, 80, 49)
            $graphics.DrawLine($arrow, 92, 35, 80, 49)
        } else {
            $graphics.DrawLine($arrow, 4, 35, 16, 49)
            $graphics.DrawLine($arrow, 28, 35, 16, 49)
        }
        $format.Alignment = [System.Drawing.StringAlignment]::Center
        $format.LineAlignment = [System.Drawing.StringAlignment]::Center
        $graphics.DrawString('90', $font, $white,
            [System.Drawing.RectangleF]::new(23, 25, 50, 48), $format)
    } finally {
        $ring.Dispose(); $arrow.Dispose(); $white.Dispose()
        $font.Dispose(); $format.Dispose()
    }
}

$icons = [ordered]@{
    'generic-mouse-left' = 'left'
    'generic-mouse-right' = 'right'
    'generic-mouse-middle' = 'middle'
    'generic-wheel-up' = 'up'
    'generic-wheel-down' = 'down'
    'fusion-design-roll90' = 'clockwise'
    'fusion-design-roll90-ccw' = 'counterclockwise'
}
foreach ($item in $icons.GetEnumerator()) {
    $bitmap = [System.Drawing.Bitmap]::new(96, 96, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)
        if ($item.Value -in @('clockwise','counterclockwise')) {
            Draw-Roll $graphics ($item.Value -eq 'clockwise')
        } else {
            Draw-Mouse $graphics $item.Value
        }
        $destination = Join-Path $PSScriptRoot "$($item.Key).png"
        $bitmap.Save($destination, [System.Drawing.Imaging.ImageFormat]::Png)
        Write-Output $destination
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
