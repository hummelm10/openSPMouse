# Creates original 96x96 LCD pictograms for the symbolic Fusion tool catalog.
# The PNG artwork is dedicated under CC0-1.0 to the extent rights are held.
# This editable generator is GPL-3.0-only. No vendor art is used.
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

function Draw-Tool([System.Drawing.Graphics]$graphics, [string]$slug, [string]$label,
                   [string]$badge = '') {
    $white = New-Pen '#F4F9FF' 6
    $teal = New-Pen '#1CC7BB' 6
    $amber = New-Pen '#FFAF32' 6
    $whiteBrush = New-Brush '#F4F9FF'
    $tealBrush = New-Brush '#1CC7BB'
    $navyBrush = New-Brush '#274C77'
    try {
        switch -Regex ($slug) {
            '^(create-sketch)$' {
                $graphics.FillRectangle($navyBrush, 15, 18, 66, 60)
                $graphics.DrawRectangle($white, 15, 18, 66, 60)
                $grid = New-Pen '#6388A7' 2
                try {
                    foreach ($x in @(37, 59)) { $graphics.DrawLine($grid, $x, 22, $x, 73) }
                    foreach ($y in @(38, 58)) { $graphics.DrawLine($grid, 19, $y, 76, $y) }
                } finally { $grid.Dispose() }
                $graphics.DrawLine($teal, 27, 67, 66, 28)
                $graphics.FillEllipse($tealBrush, 21, 62, 11, 11)
                break
            }
            '(^|-)extrude$' {
                $graphics.FillRectangle($navyBrush, 16, 54, 47, 28)
                $graphics.DrawRectangle($white, 16, 54, 47, 28)
                $graphics.DrawRectangle($teal, 29, 19, 47, 28)
                $graphics.DrawLine($white, 16, 54, 29, 19)
                $graphics.DrawLine($white, 63, 54, 76, 19)
                $graphics.DrawLine($amber, 82, 70, 82, 46)
                $graphics.DrawLine($amber, 75, 52, 82, 44)
                $graphics.DrawLine($amber, 89, 52, 82, 44)
                break
            }
            '(^|-)revolve$' {
                $axis = New-Pen '#FFAF32' 3
                $axis.DashPattern = [single[]]@(2, 2)
                try { $graphics.DrawLine($axis, 49, 10, 49, 86) } finally { $axis.Dispose() }
                $graphics.FillRectangle($navyBrush, 25, 45, 21, 30)
                $graphics.DrawRectangle($white, 25, 45, 21, 30)
                $graphics.DrawArc($teal, 18, 18, 64, 60, 195, 280)
                $graphics.DrawLine($teal, 72, 23, 81, 29)
                $graphics.DrawLine($teal, 72, 23, 68, 33)
                break
            }
            '^sweep$' {
                # A profile following a curved path, drawn without app artwork.
                $graphics.DrawEllipse($white, 15, 48, 25, 25)
                $graphics.DrawArc($teal, 28, 13, 54, 62, 130, 200)
                $graphics.DrawLine($amber, 77, 54, 82, 64)
                $graphics.DrawLine($amber, 77, 54, 67, 58)
                break
            }
            '^loft$' {
                # Two different sections linked by a tapered body.
                $graphics.DrawEllipse($white, 18, 62, 58, 22)
                $graphics.DrawEllipse($teal, 34, 15, 27, 13)
                $graphics.DrawLine($white, 18, 73, 34, 22)
                $graphics.DrawLine($white, 76, 73, 61, 22)
                break
            }
            '^chamfer$' {
                $graphics.DrawLine($white, 19, 17, 19, 78)
                $graphics.DrawLine($white, 19, 78, 80, 78)
                $graphics.DrawLine($teal, 20, 51, 47, 78)
                $graphics.DrawLine($amber, 32, 48, 51, 67)
                break
            }
            '^fillet$' {
                $graphics.DrawLine($white, 20, 18, 20, 77)
                $graphics.DrawLine($white, 20, 77, 79, 77)
                $graphics.DrawArc($teal, 27, 27, 48, 48, 90, 90)
                $graphics.FillEllipse($tealBrush, 24, 63, 11, 11)
                break
            }
            '^hole$' {
                $graphics.FillRectangle($navyBrush, 15, 20, 66, 56)
                $graphics.DrawRectangle($white, 15, 20, 66, 56)
                $graphics.DrawEllipse($teal, 32, 32, 33, 33)
                $graphics.DrawEllipse($white, 42, 42, 13, 13)
                $graphics.DrawLine($amber, 48, 12, 48, 28)
                $graphics.DrawLine($amber, 41, 23, 48, 30)
                $graphics.DrawLine($amber, 55, 23, 48, 30)
                break
            }
            '^pcb3d-edit-outline$' {
                $outline = New-Pen '#FFAF32' 4
                $outline.DashPattern = [single[]]@(3, 2)
                try { $graphics.DrawRectangle($outline, 16, 24, 64, 49) }
                finally { $outline.Dispose() }
                foreach ($point in @(@(16, 24), @(80, 24), @(16, 73), @(80, 73))) {
                    $graphics.FillEllipse($tealBrush, $point[0] - 4, $point[1] - 4, 8, 8)
                }
                break
            }
            '^pcb3d-define-board$' {
                $graphics.FillRectangle($navyBrush, 14, 25, 68, 48)
                $graphics.DrawRectangle($white, 14, 25, 68, 48)
                $graphics.DrawLine($teal, 21, 34, 75, 34)
                $graphics.DrawLine($teal, 21, 64, 75, 64)
                $graphics.FillEllipse($tealBrush, 20, 42, 12, 12)
                $graphics.FillEllipse($tealBrush, 65, 42, 12, 12)
                break
            }
            '^pcb3d-create-sketch$' {
                $graphics.DrawRectangle($white, 15, 21, 66, 55)
                $grid = New-Pen '#6388A7' 2
                try {
                    foreach ($x in @(37, 59)) { $graphics.DrawLine($grid, $x, 24, $x, 73) }
                    foreach ($y in @(39, 57)) { $graphics.DrawLine($grid, 18, $y, 78, $y) }
                } finally { $grid.Dispose() }
                $graphics.DrawLine($teal, 25, 66, 65, 30)
                $graphics.FillEllipse($tealBrush, 21, 62, 9, 9)
                $graphics.FillEllipse($tealBrush, 61, 26, 9, 9)
                break
            }
            '^pcb3d-hole$' {
                $graphics.DrawRectangle($white, 16, 23, 64, 50)
                $graphics.DrawEllipse($teal, 34, 35, 28, 28)
                $graphics.DrawEllipse($amber, 43, 44, 10, 10)
                break
            }
            '^pcb3d-move-component$' {
                $graphics.DrawRectangle($white, 17, 32, 39, 32)
                $graphics.DrawRectangle($teal, 27, 23, 39, 32)
                $graphics.DrawLine($amber, 56, 69, 78, 69)
                $graphics.DrawLine($amber, 68, 60, 78, 69)
                $graphics.DrawLine($amber, 68, 78, 78, 69)
                break
            }
            '^pcb3d-flip-component$' {
                $graphics.DrawRectangle($white, 26, 38, 44, 28)
                $graphics.DrawArc($teal, 16, 12, 64, 67, 185, 180)
                $graphics.DrawLine($amber, 22, 44, 17, 31)
                $graphics.DrawLine($amber, 22, 44, 34, 36)
                break
            }
            '^pcb3d-link-2d$' {
                $graphics.DrawRectangle($white, 11, 28, 31, 40)
                $graphics.DrawRectangle($teal, 54, 28, 31, 40)
                $graphics.DrawLine($amber, 34, 45, 62, 54)
                $graphics.DrawLine($amber, 34, 54, 62, 45)
                break
            }
            '^pcb3d-settings$' {
                $graphics.DrawRectangle($white, 13, 23, 70, 51)
                $graphics.DrawEllipse($teal, 34, 33, 29, 29)
                $graphics.DrawEllipse($amber, 44, 43, 9, 9)
                foreach ($angle in @(0, 45, 90, 135, 180, 225, 270, 315)) {
                    $radians = [Math]::PI * $angle / 180
                    $x1 = 48 + 18 * [Math]::Cos($radians)
                    $y1 = 48 + 18 * [Math]::Sin($radians)
                    $x2 = 48 + 25 * [Math]::Cos($radians)
                    $y2 = 48 + 25 * [Math]::Sin($radians)
                    $graphics.DrawLine($teal, [single]$x1, [single]$y1, [single]$x2, [single]$y2)
                }
                break
            }
            '^sketch-arc$' {
                $graphics.DrawArc($teal, 16, 19, 65, 61, 185, 170)
                $graphics.FillEllipse($whiteBrush, 12, 46, 10, 10)
                $graphics.FillEllipse($whiteBrush, 76, 48, 10, 10)
                break
            }
            '^sketch-slot$' {
                $graphics.DrawArc($white, 15, 26, 42, 44, 90, 180)
                $graphics.DrawArc($white, 39, 26, 42, 44, 270, 180)
                $graphics.DrawLine($teal, 36, 26, 60, 26)
                $graphics.DrawLine($teal, 36, 70, 60, 70)
                break
            }
            '^sketch-trim$' {
                $graphics.DrawLine($white, 18, 27, 40, 48)
                $graphics.DrawLine($white, 56, 48, 78, 69)
                $graphics.DrawLine($teal, 18, 69, 78, 27)
                $graphics.DrawLine($amber, 45, 42, 51, 54)
                break
            }
            '^sketch-offset$' {
                $graphics.DrawArc($white, 15, 17, 65, 63, 190, 155)
                $graphics.DrawArc($teal, 26, 28, 48, 47, 190, 155)
                break
            }
            '^sketch-mirror$' {
                $axis = New-Pen '#FFAF32' 3
                $axis.DashPattern = [single[]]@(2, 2)
                try { $graphics.DrawLine($axis, 48, 12, 48, 84) } finally { $axis.Dispose() }
                $graphics.DrawLine($white, 17, 72, 35, 25)
                $graphics.DrawLine($white, 35, 25, 40, 72)
                $graphics.DrawLine($teal, 79, 72, 61, 25)
                $graphics.DrawLine($teal, 61, 25, 56, 72)
                break
            }
            default {
                # A compact, original badge keeps uncommon commands distinct even
                # when a specialized pictogram is not yet drawn for the command.
                $palette = @('#1CC7BB', '#6DA8FF', '#FFAF32', '#B798EF', '#7DD6A1')
                $hash = 0
                foreach ($character in $slug.ToCharArray()) { $hash += [int]$character }
                $accentHex = $palette[$hash % $palette.Count]
                $accent = New-Pen $accentHex 5
                $accentBrush = New-Brush $accentHex
                try {
                    $graphics.FillRectangle($navyBrush, 10, 10, 76, 76)
                    $graphics.DrawRectangle($white, 10, 10, 76, 76)
                    $graphics.DrawLine($accent, 19, 80, 77, 80)
                    $graphics.FillEllipse($accentBrush, 12, 12, 12, 12)
                    $parts = @($slug.Split('-') | Where-Object { $_.Length -gt 0 })
                    $glyph = if ($badge) { $badge } elseif ($parts.Count -ge 2) {
                        ($parts[0].Substring(0, 1) + $parts[1].Substring(0, 1)).ToUpperInvariant()
                    } else { $slug.Substring(0, [Math]::Min(2, $slug.Length)).ToUpperInvariant() }
                    $font = [System.Drawing.Font]::new('Segoe UI', 30, [System.Drawing.FontStyle]::Bold,
                        [System.Drawing.GraphicsUnit]::Pixel)
                    $format = [System.Drawing.StringFormat]::new()
                    try {
                        $format.Alignment = [System.Drawing.StringAlignment]::Center
                        $format.LineAlignment = [System.Drawing.StringAlignment]::Center
                        $graphics.DrawString($glyph, $font, $whiteBrush,
                            [System.Drawing.RectangleF]::new(11, 19, 74, 56), $format)
                    } finally { $font.Dispose(); $format.Dispose() }
                } finally { $accent.Dispose(); $accentBrush.Dispose() }
            }
        }
    } finally {
        $white.Dispose(); $teal.Dispose(); $amber.Dispose()
        $whiteBrush.Dispose(); $tealBrush.Dispose(); $navyBrush.Dispose()
    }
}

function Draw-SolidCraftTool([System.Drawing.Graphics]$graphics, [string]$slug,
                             [string]$badge) {
    # These are OpenSPMouse's own schematic symbols. The larger shape conveys
    # the kind of tool at LCD size; the corner badge distinguishes siblings.
    $white = New-Pen '#F4F9FF' 5
    $teal = New-Pen '#1CC7BB' 5
    $amber = New-Pen '#FFAF32' 4
    $muted = New-Pen '#7EA5C3' 2
    $navyBrush = New-Brush '#274C77'
    $tealBrush = New-Brush '#1CC7BB'
    $amberBrush = New-Brush '#FFAF32'
    $whiteBrush = New-Brush '#F4F9FF'
    try {
        $graphics.FillRectangle($navyBrush, 8, 8, 80, 80)
        $graphics.DrawRectangle($white, 8, 8, 80, 80)
        switch -Regex ($slug) {
            '^weld-create$' {
                # Two joined plates with a bright weld seam and sparks.
                $graphics.DrawLine($white, 18, 26, 47, 56)
                $graphics.DrawLine($white, 47, 56, 77, 26)
                $graphics.DrawLine($teal, 19, 64, 47, 56)
                $graphics.DrawLine($teal, 47, 56, 76, 64)
                foreach ($spark in @(@(47, 30, 47, 39), @(30, 39, 37, 45),
                                      @(64, 39, 57, 45), @(40, 21, 43, 30),
                                      @(54, 21, 51, 30))) {
                    $graphics.DrawLine($amber, $spark[0], $spark[1], $spark[2], $spark[3])
                }
                break
            }
            '^frame-member$' {
                # An I-beam in perspective with separate visible end caps.
                $graphics.DrawLine($white, 23, 24, 62, 13)
                $graphics.DrawLine($white, 23, 24, 23, 69)
                $graphics.DrawLine($white, 23, 69, 62, 80)
                $graphics.DrawLine($teal, 62, 13, 62, 80)
                $graphics.DrawLine($teal, 15, 24, 31, 24)
                $graphics.DrawLine($teal, 15, 69, 31, 69)
                $graphics.DrawLine($white, 54, 13, 70, 13)
                $graphics.DrawLine($white, 54, 80, 70, 80)
                break
            }
            '^(component|joint|motion|assembly)-' {
                # Two parts connected at a joint.
                $graphics.DrawRectangle($white, 16, 28, 25, 32)
                $graphics.DrawRectangle($teal, 56, 28, 25, 32)
                $graphics.DrawLine($amber, 40, 44, 57, 44)
                $graphics.FillEllipse($amberBrush, 44, 38, 12, 12)
                break
            }
            '^(file|pointcloud|canvas|parts|sketch-insert)-' {
                # A source page being brought into the design.
                $graphics.DrawRectangle($white, 17, 16, 43, 59)
                $graphics.DrawLine($muted, 24, 28, 48, 28)
                $graphics.DrawLine($muted, 24, 39, 48, 39)
                $graphics.DrawLine($teal, 47, 56, 77, 56)
                $graphics.DrawLine($teal, 68, 47, 78, 56)
                $graphics.DrawLine($teal, 68, 65, 78, 56)
                break
            }
            '^inspect-' {
                # Magnifier over a measured solid.
                $graphics.DrawRectangle($white, 17, 26, 35, 37)
                $graphics.DrawLine($muted, 17, 26, 29, 16)
                $graphics.DrawLine($muted, 52, 26, 64, 16)
                $graphics.DrawEllipse($teal, 40, 38, 29, 29)
                $graphics.DrawLine($amber, 64, 64, 78, 78)
                break
            }
            '^(annotation|note|sketch-dimension|sketch-brush)-' {
                # A callout with a leader pointing to geometry.
                $graphics.DrawRectangle($white, 16, 18, 58, 35)
                $graphics.DrawLine($teal, 23, 30, 63, 30)
                $graphics.DrawLine($teal, 23, 40, 51, 40)
                $graphics.DrawLine($amber, 45, 53, 29, 76)
                $graphics.DrawLine($amber, 29, 76, 43, 70)
                break
            }
            '^(parameters|config|material|appearance|timeline|plastic|document|sheet-manage)-' {
                # Three adjustable controls for design settings and metadata.
                foreach ($x in @(25, 46, 67)) {
                    $graphics.DrawLine($white, $x, 20, $x, 72)
                }
                $graphics.FillEllipse($tealBrush, 18, 30, 14, 14)
                $graphics.FillEllipse($amberBrush, 39, 49, 14, 14)
                $graphics.FillEllipse($tealBrush, 60, 26, 14, 14)
                break
            }
            '^view-' {
                # A simple view cube and an orbit arc.
                $graphics.DrawLine($white, 47, 18, 70, 31)
                $graphics.DrawLine($white, 70, 31, 47, 44)
                $graphics.DrawLine($white, 47, 44, 24, 31)
                $graphics.DrawLine($white, 24, 31, 47, 18)
                $graphics.DrawLine($teal, 24, 31, 24, 62)
                $graphics.DrawLine($teal, 70, 31, 70, 62)
                $graphics.DrawLine($teal, 47, 44, 47, 75)
                $graphics.DrawLine($white, 24, 62, 47, 75)
                $graphics.DrawLine($white, 47, 75, 70, 62)
                break
            }
            '^sheet-' {
                # A sheet with a bent lip.
                $graphics.DrawLine($white, 17, 59, 59, 72)
                $graphics.DrawLine($white, 59, 72, 77, 45)
                $graphics.DrawLine($teal, 17, 31, 59, 44)
                $graphics.DrawLine($teal, 59, 44, 77, 17)
                $graphics.DrawLine($white, 17, 31, 17, 59)
                $graphics.DrawLine($amber, 59, 44, 59, 72)
                break
            }
            '^(frame|weld)-' {
                # Crossed members, a simple frame fabrication symbol.
                $graphics.DrawLine($white, 20, 18, 20, 73)
                $graphics.DrawLine($white, 20, 18, 73, 18)
                $graphics.DrawLine($teal, 20, 73, 73, 73)
                $graphics.DrawLine($teal, 73, 18, 73, 73)
                $graphics.DrawLine($amber, 21, 72, 72, 19)
                break
            }
            default {
                # The remaining shared Sketch command gets a drawn sketch plane.
                $graphics.DrawRectangle($white, 17, 20, 60, 56)
                foreach ($x in @(37, 57)) { $graphics.DrawLine($muted, $x, 23, $x, 73) }
                foreach ($y in @(39, 58)) { $graphics.DrawLine($muted, 20, $y, 74, $y) }
                $graphics.DrawLine($teal, 27, 67, 65, 29)
            }
        }

        $badgeBackground = New-Brush '#12263B'
        $badgeFont = [System.Drawing.Font]::new('Segoe UI', 15,
            [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $badgeFormat = [System.Drawing.StringFormat]::new()
        try {
            $graphics.FillRectangle($badgeBackground, 57, 61, 30, 25)
            $graphics.DrawRectangle($amber, 57, 61, 30, 25)
            $badgeFormat.Alignment = [System.Drawing.StringAlignment]::Center
            $badgeFormat.LineAlignment = [System.Drawing.StringAlignment]::Center
            $graphics.DrawString($badge, $badgeFont, $whiteBrush,
                [System.Drawing.RectangleF]::new(58, 62, 28, 23), $badgeFormat)
        } finally {
            $badgeBackground.Dispose(); $badgeFont.Dispose(); $badgeFormat.Dispose()
        }
    } finally {
        $white.Dispose(); $teal.Dispose(); $amber.Dispose(); $muted.Dispose()
        $navyBrush.Dispose(); $tealBrush.Dispose(); $amberBrush.Dispose(); $whiteBrush.Dispose()
    }
}

foreach ($source in @(
    @{ Manifest = 'fusion-tools.tsv'; Prefix = 'fusion-tool-' },
    @{ Manifest = 'mitcad-tabs.tsv'; Prefix = 'mitcad-tab-' },
    @{ Manifest = 'solidcraft-tabs.tsv'; Prefix = 'solidcraft-tab-' }
)) {
    $manifest = Join-Path $PSScriptRoot $source.Manifest
    if (-not (Test-Path -LiteralPath $manifest)) { throw "Icon manifest is missing: $manifest" }
    foreach ($row in (Get-Content -LiteralPath $manifest -Encoding UTF8)) {
        if ([string]::IsNullOrWhiteSpace($row) -or $row.StartsWith('#')) { continue }
        $columns = $row.Split("`t")
        if ($columns.Length -lt 2 -or $columns.Length -gt 3) {
            throw "Invalid icon manifest row: $row"
        }
        $slug = $columns[0]
        if ($slug -eq 'slug' -and $columns[1] -eq 'label') { continue }
        if ($slug -notmatch '^[a-z0-9]+(?:-[a-z0-9]+)*$') { throw "Invalid tool slug: $slug" }
        $badge = if ($columns.Length -eq 3) { $columns[2] } else { '' }
        if ($badge -and $badge -cnotmatch '^[A-Z0-9]{1,2}$') {
            throw "Invalid icon badge: $badge"
        }
        $bitmap = [System.Drawing.Bitmap]::new(96, 96, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
            $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.Clear([System.Drawing.Color]::Transparent)
            if ($source.Prefix -eq 'solidcraft-tab-') {
                Draw-SolidCraftTool $graphics $slug $badge
            } else {
                Draw-Tool $graphics $slug $columns[1] $badge
            }
            $destination = Join-Path $PSScriptRoot ($source.Prefix + $slug + '.png')
            $bitmap.Save($destination, [System.Drawing.Imaging.ImageFormat]::Png)
            Write-Output $destination
        } finally { $graphics.Dispose(); $bitmap.Dispose() }
    }
}
