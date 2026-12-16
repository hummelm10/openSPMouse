[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$DestinationDirectory
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$cache = Join-Path $root 'artifacts\vendor-tools\zadig'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
New-Item -ItemType Directory -Path $DestinationDirectory -Force | Out-Null

# These hashes pin the official v1.5.1 release downloaded on 2026-12-15.
# The executable is also checked against its Akeo Consulting Authenticode signature.
$downloads = @(
    @{
        Name = 'zadig-2.9.exe'
        Url = 'https://github.com/pbatard/libwdi/releases/download/v1.5.1/zadig-2.9.exe'
        Sha256 = '4ECAA95DF3DA3621486A043AEF8B3050B8BAFE7C901402871E816229EF82039B'
    },
    @{
        Name = 'libwdi-v1.5.1-source.zip'
        Url = 'https://github.com/pbatard/libwdi/archive/refs/tags/v1.5.1.zip'
        Sha256 = '746547AAF927CAE44C75512D763941805928427F4BA4DF3DBB40C3F7F561821E'
    }
)

foreach ($item in $downloads) {
    $cachedFile = Join-Path $cache $item.Name
    if (-not (Test-Path -LiteralPath $cachedFile -PathType Leaf)) {
        $temporaryFile = Join-Path $cache ("$($item.Name).$([Guid]::NewGuid().ToString('N')).download")
        try {
            Invoke-WebRequest -Uri $item.Url -OutFile $temporaryFile -UseBasicParsing
            $downloadedHash = (Get-FileHash -LiteralPath $temporaryFile -Algorithm SHA256).Hash
            if ($downloadedHash -ne $item.Sha256) {
                throw "Official Zadig download hash mismatch for $($item.Name)."
            }
            Move-Item -LiteralPath $temporaryFile -Destination $cachedFile
        } finally {
            if (Test-Path -LiteralPath $temporaryFile -PathType Leaf) {
                Remove-Item -LiteralPath $temporaryFile
            }
        }
    }

    $actualHash = (Get-FileHash -LiteralPath $cachedFile -Algorithm SHA256).Hash
    if ($actualHash -ne $item.Sha256) {
        throw "Cached Zadig file has the wrong hash: $cachedFile"
    }
    if ($item.Name -eq 'zadig-2.9.exe') {
        $signature = Get-AuthenticodeSignature -LiteralPath $cachedFile
        if ($signature.Status -ne 'Valid' -or
            $signature.SignerCertificate.Subject -notmatch '(^|,\s*)CN=Akeo Consulting(,|$)') {
            throw 'Zadig executable must have a valid Akeo Consulting Authenticode signature.'
        }
    }
    Copy-Item -LiteralPath $cachedFile -Destination (Join-Path $DestinationDirectory $item.Name) -Force
}

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Zadig-NOTICE.txt') `
    -Destination (Join-Path $DestinationDirectory 'Zadig-NOTICE.txt') -Force
Write-Host "Verified Zadig 2.9 and corresponding GPL source in $DestinationDirectory"
