# Checks the stock SolidCraft ui.start IDs against an installed SolidCraft CLI.
# Run against the same SolidCraft version as the desktop app. The optional CSV
# report belongs in local-data/ (ignored by Git); no vendor registry is copied.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$CliPath,
    [string]$ReportPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$main = Get-Content -Raw -LiteralPath (Join-Path $root 'src/OpenSPMouse.Core/Profiles/SolidCraftDefaults.cs')
$main = $main.Split('internal static ButtonBinding[] PreviousSurfaceButtons')[0]
$tabs = Get-Content -Raw -LiteralPath (Join-Path $root 'src/OpenSPMouse.Core/Profiles/SolidCraftTabDefaults.cs')
$ids = @([regex]::Matches($main + "`n" + $tabs, 'T\("[^"]+",\s*"(?<id>[a-z0-9._]+)"') |
    ForEach-Object { $_.Groups['id'].Value } | Sort-Object -Unique)
if ($ids.Count -eq 0) { throw 'No SolidCraft starter command IDs were found.' }

$output = & $CliPath commands
if ($LASTEXITCODE -ne 0) { throw "SolidCraft CLI exited with code $LASTEXITCODE." }
$registry = ($output -join "`n") | ConvertFrom-Json -NoEnumerate
$byId = @{}
foreach ($record in $registry) { $byId[$record.id] = $record }

$pickerCommands = @(
    'file.insert_step', 'file.insert_mesh', 'file.insert_gerber',
    'pointcloud.insert', 'canvas.insert', 'canvas.decal',
    'sketch.insert_dxf', 'sketch.insert_svg'
)
$rows = foreach ($id in $ids) {
    $record = $byId[$id]
    $reason = if ($null -ne $record) { [string]$record.disabled_reason } else { '' }
    $status = if ($null -eq $record) { 'Missing' }
        elseif ($record.enabled) { 'Enabled' }
        elseif ($reason -match 'sketch|select|active|edit|body|face|plane|component|workspace') {
            'Context-dependent'
        } else { 'Disabled' }
    [pscustomobject]@{
        CommandId = $id
        RegistryStatus = $status
        DisabledReason = $reason
        OpensFileChooser = $id -in $pickerCommands
    }
}
if ($ReportPath) {
    $absolute = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $absolute) | Out-Null
    $rows | Export-Csv -Encoding utf8 -LiteralPath $absolute
}
$rows | Group-Object RegistryStatus | Sort-Object Name |
    ForEach-Object { Write-Output ("{0}: {1}" -f $_.Name, $_.Count) }
Write-Output ("Total stock command IDs: {0}; file chooser commands: {1}" -f
    $rows.Count, @($rows | Where-Object OpensFileChooser).Count)
$rows | Where-Object RegistryStatus -ne 'Enabled' |
    Format-Table CommandId, RegistryStatus, DisabledReason -AutoSize | Out-String | Write-Output
if ($rows | Where-Object { $_.RegistryStatus -in 'Missing', 'Disabled' }) { exit 1 }
