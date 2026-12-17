# Draws original mouse, view-roll, and editing-action LCD icons at 96x96.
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

function Draw-UndoRedo([System.Drawing.Graphics]$graphics, [bool]$redo) {
    $curve = New-Pen '#1CC7BB' 10
    $arrow = New-Pen '#FFAF32' 8
    try {
        if ($redo) {
            $graphics.DrawBezier($curve, 20, 75, 13, 40, 37, 18, 71, 36)
            $graphics.DrawLine($arrow, 55, 18, 76, 38)
            $graphics.DrawLine($arrow, 55, 53, 76, 38)
        } else {
            $graphics.DrawBezier($curve, 76, 75, 83, 40, 59, 18, 25, 36)
            $graphics.DrawLine($arrow, 41, 18, 20, 38)
            $graphics.DrawLine($arrow, 41, 53, 20, 38)
        }
    } finally { $curve.Dispose(); $arrow.Dispose() }
}

function Draw-Copy([System.Drawing.Graphics]$graphics) {
    $outline = New-Pen '#F4F9FF' 5
    $back = New-Pen '#1CC7BB' 5
    $lines = New-Pen '#A6C3DA' 4
    $fill = New-Brush '#274C77'
    try {
        $graphics.FillRectangle($fill, 19, 11, 47, 59)
        $graphics.DrawRectangle($back, 19, 11, 47, 59)
        $graphics.FillRectangle($fill, 34, 27, 45, 58)
        $graphics.DrawRectangle($outline, 34, 27, 45, 58)
        $graphics.DrawLine($lines, 44, 47, 69, 47)
        $graphics.DrawLine($lines, 44, 58, 69, 58)
        $graphics.DrawLine($lines, 44, 69, 62, 69)
    } finally { $outline.Dispose(); $back.Dispose(); $lines.Dispose(); $fill.Dispose() }
}

function Draw-Paste([System.Drawing.Graphics]$graphics) {
    $outline = New-Pen '#F4F9FF' 5
    $clipOutline = New-Pen '#1CC7BB' 5
    $lines = New-Pen '#A6C3DA' 4
    $fill = New-Brush '#274C77'
    try {
        $graphics.FillRectangle($fill, 20, 19, 56, 67)
        $graphics.DrawRectangle($outline, 20, 19, 56, 67)
        $graphics.FillRectangle($fill, 32, 8, 32, 21)
        $graphics.DrawRectangle($clipOutline, 32, 8, 32, 21)
        $graphics.DrawLine($lines, 31, 46, 65, 46)
        $graphics.DrawLine($lines, 31, 59, 65, 59)
        $graphics.DrawLine($lines, 31, 72, 57, 72)
    } finally { $outline.Dispose(); $clipOutline.Dispose(); $lines.Dispose(); $fill.Dispose() }
}

function Draw-Cut([System.Drawing.Graphics]$graphics) {
    $blades = New-Pen '#F4F9FF' 6
    $handles = New-Pen '#1CC7BB' 6
    $pivot = New-Brush '#FFAF32'
    try {
        $graphics.DrawLine($blades, 38, 55, 81, 16)
        $graphics.DrawLine($blades, 38, 39, 81, 80)
        $graphics.DrawEllipse($handles, 10, 20, 27, 24)
        $graphics.DrawEllipse($handles, 10, 52, 27, 24)
        $graphics.FillEllipse($pivot, 48, 42, 11, 11)
    } finally { $blades.Dispose(); $handles.Dispose(); $pivot.Dispose() }
}

function Draw-Save([System.Drawing.Graphics]$graphics) {
    $outline = New-Pen '#1CC7BB' 6
    $detail = New-Pen '#F4F9FF' 5
    $fill = New-Brush '#274C77'
    $notch = New-Brush '#FFAF32'
    try {
        $graphics.FillRectangle($fill, 16, 10, 64, 76)
        $graphics.DrawRectangle($outline, 16, 10, 64, 76)
        $graphics.DrawRectangle($detail, 28, 11, 39, 26)
        $graphics.FillRectangle($notch, 56, 17, 7, 15)
        $graphics.DrawRectangle($detail, 27, 57, 42, 29)
    } finally { $outline.Dispose(); $detail.Dispose(); $fill.Dispose(); $notch.Dispose() }
}

function Draw-Search([System.Drawing.Graphics]$graphics) {
    $ring = New-Pen '#1CC7BB' 8
    $handle = New-Pen '#FFAF32' 10
    $glint = New-Pen '#F4F9FF' 4
    try {
        $graphics.DrawEllipse($ring, 15, 12, 53, 53)
        $graphics.DrawLine($handle, 61, 62, 82, 83)
        $graphics.DrawArc($glint, 25, 22, 31, 31, 205, 80)
    } finally { $ring.Dispose(); $handle.Dispose(); $glint.Dispose() }
}

function Draw-ShortcutToolbar([System.Drawing.Graphics]$graphics) {
    $outline = New-Pen '#F4F9FF' 5
    $tile = New-Pen '#1CC7BB' 5
    $highlight = New-Brush '#FFAF32'
    $background = New-Brush '#274C77'
    try {
        $graphics.FillRectangle($background, 10, 23, 76, 51)
        $graphics.DrawRectangle($outline, 10, 23, 76, 51)
        $graphics.DrawRectangle($tile, 18, 34, 18, 26)
        $graphics.FillRectangle($highlight, 43, 34, 18, 26)
        $graphics.DrawRectangle($tile, 68, 34, 10, 26)
    } finally { $outline.Dispose(); $tile.Dispose()
        $highlight.Dispose(); $background.Dispose() }
}

$icons = [ordered]@{
    'generic-mouse-left' = 'left'
    'generic-mouse-right' = 'right'
    'generic-mouse-middle' = 'middle'
    'generic-wheel-up' = 'up'
    'generic-wheel-down' = 'down'
    'fusion-design-roll90' = 'clockwise'
    'fusion-design-roll90-ccw' = 'counterclockwise'
    'generic-undo' = 'undo'
    'generic-redo' = 'redo'
    'generic-copy' = 'copy'
    'generic-paste' = 'paste'
    'generic-cut' = 'cut'
    'generic-save' = 'save'
    'onshape-search' = 'search'
    'onshape-toolbar' = 'toolbar'
}
foreach ($item in $icons.GetEnumerator()) {
    $bitmap = [System.Drawing.Bitmap]::new(96, 96, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)
        switch ($item.Value) {
            { $_ -in @('clockwise','counterclockwise') } {
                Draw-Roll $graphics ($item.Value -eq 'clockwise')
                break
            }
            { $_ -in @('undo','redo') } {
                Draw-UndoRedo $graphics ($item.Value -eq 'redo')
                break
            }
            'copy' { Draw-Copy $graphics; break }
            'paste' { Draw-Paste $graphics; break }
            'cut' { Draw-Cut $graphics; break }
            'save' { Draw-Save $graphics; break }
            'search' { Draw-Search $graphics; break }
            'toolbar' { Draw-ShortcutToolbar $graphics; break }
            default { Draw-Mouse $graphics $item.Value }
        }
        $destination = Join-Path $PSScriptRoot "$($item.Key).png"
        $bitmap.Save($destination, [System.Drawing.Imaging.ImageFormat]::Png)
        Write-Output $destination
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
