[CmdletBinding()]
param(
    [ValidatePattern('^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-(?:(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$')]
    [string]$Version = '0.1.0-preview.1',
    [string]$IsccPath,
    [switch]$PublishOnly
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src\OpenSPMouse.App\OpenSPMouse.App.csproj'
$publishDir = Join-Path $root 'artifacts\publish\win-x64'
$driverToolsDir = Join-Path $root 'artifacts\installer-tools\lcd'
$installerScript = Join-Path $PSScriptRoot 'OpenSPMouse.iss'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 10 SDK is required to build the application.'
}

dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --output $publishDir `
    -p:PublishTrimmed=false "-p:Version=$Version" -p:OpenSPMouseUpdateChannel=stable
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

$publishedExe = Join-Path $publishDir 'OpenSPMouse.App.exe'
if (-not (Test-Path -LiteralPath $publishedExe -PathType Leaf)) {
    throw "The expected application executable was not published: $publishedExe"
}

if ($PublishOnly) {
    Write-Host "Self-contained application published to $publishDir"
    return
}

& (Join-Path $PSScriptRoot 'Prepare-Zadig.ps1') -DestinationDirectory $driverToolsDir

if (-not $IsccPath) {
    $compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($compiler) {
        $IsccPath = $compiler.Source
    } else {
        foreach ($candidate in @(
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
            "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 7\ISCC.exe"
        )) {
            if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                $IsccPath = $candidate
                break
            }
        }
    }
}

if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath -PathType Leaf)) {
    throw 'Inno Setup 6.3 or newer is required to compile the installer. Install it from https://jrsoftware.org/isdl.php or pass -IsccPath.'
}

& $IsccPath /Qp "/DAppVersion=$Version" "/DPublishDir=$publishDir" `
    "/DDriverToolsDir=$driverToolsDir" $installerScript
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup failed with exit code $LASTEXITCODE."
}

$installer = Join-Path $root "artifacts\installer\OpenSPMouse-$Version-win-x64.exe"
if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) {
    throw "Inno Setup completed but the expected installer was not found: $installer"
}
Write-Host "Application installer built at $installer"
