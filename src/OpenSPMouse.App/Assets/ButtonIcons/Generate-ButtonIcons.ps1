# Draws the original OpenSPMouse LCD pictograms at 96x96. The PNG artwork is
# dedicated under CC0-1.0; this editable generator is GPL-3.0-only.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Color([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
function P([single]$x, [single]$y) { [System.Drawing.PointF]::new($x, $y) }
function Pen([string]$hex, [single]$width) {
    $pen = [System.Drawing.Pen]::new((Color $hex), $width)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    return $pen
}
function Brush([string]$hex) { [System.Drawing.SolidBrush]::new((Color $hex)) }
function Poly([System.Drawing.Graphics]$g, [System.Drawing.PointF[]]$points,
              [System.Drawing.Brush]$fill, [System.Drawing.Pen]$outline) {
    $g.FillPolygon($fill, $points)
    $g.DrawPolygon($outline, $points)
}
function Draw-Cube([System.Drawing.Graphics]$g, [string]$face) {
    $outline = Pen '#EAF5FF' 5
    $plain = Brush '#345477'
    $teal = Brush '#1CC7BB'
    $amber = Brush '#FFAF32'
    $blue = Brush '#537BC7'
    $top = [System.Drawing.PointF[]]@((P 48 10),(P 83 31),(P 48 52),(P 13 31))
    $front = [System.Drawing.PointF[]]@((P 13 31),(P 48 52),(P 48 85),(P 13 64))
    $right = [System.Drawing.PointF[]]@((P 48 52),(P 83 31),(P 83 64),(P 48 85))
    Poly $g $top $(if ($face -eq 'top') { $teal } elseif ($face -eq 'iso') { $teal } else { $plain }) $outline
    Poly $g $front $(if ($face -eq 'front') { $teal } elseif ($face -eq 'iso') { $amber } else { $plain }) $outline
    Poly $g $right $(if ($face -eq 'right') { $teal } elseif ($face -eq 'iso') { $blue } else { $plain }) $outline
    $outline.Dispose(); $plain.Dispose(); $teal.Dispose(); $amber.Dispose(); $blue.Dispose()
}

$names = @(
    'fusion-design-fit', 'fusion-design-top', 'fusion-design-front',
    'fusion-design-right', 'fusion-design-iso', 'fusion-design-bottom',
    'fusion-design-back', 'fusion-design-left', 'fusion-sketch-line',
    'fusion-sketch-rectangle', 'fusion-sketch-circle',
    'fusion-sketch-dimension', 'fusion-sketch-project'
)
foreach ($name in $names) {
    $bitmap = [System.Drawing.Bitmap]::new(96, 96, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $white = Pen '#F4F9FF' 7
    $tealPen = Pen '#1CC7BB' 7
    $amberPen = Pen '#FFAF32' 7
    $tealFill = Brush '#1CC7BB'
    $amberFill = Brush '#FFAF32'
    $navyFill = Brush '#274C77'

    switch ($name) {
        'fusion-design-fit' {
            $graphics.FillRectangle($navyFill, 29, 29, 38, 38)
            $graphics.DrawRectangle($white, 29, 29, 38, 38)
            foreach ($corner in @(
                @(11, 11, 27, 27, 19, 27, 27, 19),
                @(85, 11, 69, 27, 69, 19, 77, 27),
                @(11, 85, 27, 69, 27, 77, 19, 69),
                @(85, 85, 69, 69, 77, 69, 69, 77)
            )) {
                $graphics.DrawLine($tealPen, $corner[0], $corner[1], $corner[2], $corner[3])
                $graphics.DrawLine($tealPen, $corner[4], $corner[5], $corner[2], $corner[3])
                $graphics.DrawLine($tealPen, $corner[6], $corner[7], $corner[2], $corner[3])
            }
        }
        'fusion-design-top' { Draw-Cube $graphics 'top' }
        'fusion-design-front' { Draw-Cube $graphics 'front' }
        'fusion-design-right' { Draw-Cube $graphics 'right' }
        'fusion-design-iso' { Draw-Cube $graphics 'iso' }
        'fusion-design-bottom' {
            $graphics.FillRectangle($navyFill, 27, 14, 42, 31)
            $graphics.DrawRectangle($white, 27, 14, 42, 31)
            $graphics.DrawLine($tealPen, 48, 45, 48, 75)
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 33 61),(P 48 76),(P 63 61)))
        }
        'fusion-design-back' {
            $graphics.FillRectangle($navyFill, 27, 52, 42, 31)
            $graphics.DrawRectangle($white, 27, 52, 42, 31)
            $graphics.DrawLine($tealPen, 48, 52, 48, 21)
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 33 36),(P 48 21),(P 63 36)))
        }
        'fusion-design-left' {
            $graphics.FillRectangle($navyFill, 52, 27, 31, 42)
            $graphics.DrawRectangle($white, 52, 27, 31, 42)
            $graphics.DrawLine($tealPen, 52, 48, 21, 48)
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 36 33),(P 21 48),(P 36 63)))
        }
        'fusion-sketch-line' {
            $graphics.DrawLine($white, 20, 75, 75, 20)
            $graphics.FillEllipse($tealFill, 13, 68, 14, 14)
            $graphics.FillEllipse($tealFill, 68, 13, 14, 14)
        }
        'fusion-sketch-rectangle' {
            $graphics.DrawRectangle($white, 19, 23, 58, 50)
            foreach ($x in @(15, 70)) { foreach ($y in @(19, 66)) {
                $graphics.FillRectangle($tealFill, $x, $y, 11, 11)
            }}
        }
        'fusion-sketch-circle' {
            $graphics.DrawEllipse($white, 17, 17, 62, 62)
            $graphics.DrawLine($tealPen, 48, 48, 78, 48)
            $graphics.FillEllipse($amberFill, 42, 42, 12, 12)
        }
        'fusion-sketch-dimension' {
            $graphics.DrawLine($tealPen, 20, 19, 20, 77)
            $graphics.DrawLine($tealPen, 76, 19, 76, 77)
            $graphics.DrawLine($white, 22, 48, 74, 48)
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 32 39),(P 22 48),(P 32 57)))
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 64 39),(P 74 48),(P 64 57)))
        }
        'fusion-sketch-project' {
            $graphics.FillRectangle($navyFill, 27, 13, 42, 25)
            $graphics.DrawRectangle($white, 27, 13, 42, 25)
            $graphics.DrawLine($amberPen, 48, 43, 48, 57)
            $graphics.DrawLines($amberPen, [System.Drawing.PointF[]]@((P 40 52),(P 48 60),(P 56 52)))
            $dashed = Pen '#1CC7BB' 6
            $dashed.DashPattern = [single[]]@(1.5, 1.3)
            $graphics.DrawRectangle($dashed, 21, 66, 54, 18)
            $dashed.Dispose()
        }
    }

    $destination = Join-Path $PSScriptRoot "$name.png"
    $bitmap.Save($destination, [System.Drawing.Imaging.ImageFormat]::Png)
    $white.Dispose(); $tealPen.Dispose(); $amberPen.Dispose()
    $tealFill.Dispose(); $amberFill.Dispose(); $navyFill.Dispose()
    $graphics.Dispose(); $bitmap.Dispose()
    Write-Output $destination
}
