[CmdletBinding()]
param(
    [ValidatePattern('^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:-(?:(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$')]
    [string]$Version,
    [string]$IsccPath,
    [switch]$PublishOnly
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Version)) {
    throw 'Specify -Version with the intended release version, for example: -Version 0.1.0-preview.15.'
}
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
$productVersion = (Get-Item -LiteralPath $publishedExe).VersionInfo.ProductVersion
if ($productVersion -ne $Version -and
    -not $productVersion.StartsWith("$Version+", [StringComparison]::Ordinal)) {
    throw "Published executable version '$productVersion' does not match requested version '$Version'."
}

# Self-contained publish copies runtime binaries but not their license texts.
# Keep the Microsoft notices beside the exact build that redistributes them.
$dotnetRoot = Split-Path -Parent (Get-Command dotnet -CommandType Application).Source
if (-not (Test-Path -LiteralPath (Join-Path $dotnetRoot 'LICENSE.txt'))) {
    $dotnetRoot = $env:DOTNET_ROOT
}
if (-not $dotnetRoot) {
    throw 'The .NET installation root containing its license notices was not found.'
}
$dotnetLicense = Join-Path $dotnetRoot 'LICENSE.txt'
$dotnetThirdParty = Join-Path $dotnetRoot 'ThirdPartyNotices.txt'
foreach ($source in @($dotnetLicense, $dotnetThirdParty)) {
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "The .NET license notice required for this self-contained build is missing: $source"
    }
}
$licenseDir = Join-Path $publishDir 'licenses'
New-Item -ItemType Directory -Path $licenseDir -Force | Out-Null
Copy-Item -LiteralPath $dotnetLicense -Destination (Join-Path $licenseDir 'DotNet-Library-LICENSE.txt') -Force
Copy-Item -LiteralPath $dotnetThirdParty -Destination (Join-Path $licenseDir 'DotNet-ThirdPartyNotices.txt') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DOTNET-NOTICE.txt') -Destination $licenseDir -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DotNet-MIT-LICENSE.txt') -Destination $licenseDir -Force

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
