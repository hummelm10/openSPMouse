[CmdletBinding()]
param(
    [ValidateSet('Status', 'Guide', 'Verify', 'CheckTool', 'AuditRemoval', 'Remove', 'Rollback')]
    [string]$Action = 'Status',
    [switch]$ConfirmedByUninstaller
)

$ErrorActionPreference = 'Stop'
$mi00Id = 'USB\VID_046D&PID_C629&MI_00'
$mi01UsbId = 'USB\VID_046D&PID_C629&MI_01'
$mi01HidId = 'HID\VID_046D&PID_C629&MI_01'
$zadigHash = '4ECAA95DF3DA3621486A043AEF8B3050B8BAFE7C901402871E816229EF82039B'
$zadigPath = Join-Path $PSScriptRoot 'zadig-2.9.exe'
$stateDirectory = Join-Path $env:LOCALAPPDATA 'OpenSPMouse\driver-state'

function Get-DeviceProperty([string]$instanceId, [string]$name) {
    $property = Get-PnpDeviceProperty -InstanceId $instanceId `
        -KeyName "DEVPKEY_Device_$name" -ErrorAction SilentlyContinue
    if ($null -eq $property) { return $null }
    return $property.Data
}

function Get-ExactPresentDevice([string]$idPrefix) {
    $prefix = $idPrefix + '\'
    $devices = @(Get-PnpDevice -PresentOnly | Where-Object {
        $_.InstanceId.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
    })
    if ($devices.Count -ne 1) {
        throw "Expected one present $idPrefix device; found $($devices.Count). Connect one SpacePilot Pro and try again."
    }
    $device = $devices[0]
    $hardwareIds = @(Get-DeviceProperty $device.InstanceId 'HardwareIds')
    if (-not ($hardwareIds | Where-Object { $_ -ieq $idPrefix })) {
        throw "The selected device does not report the exact hardware ID $idPrefix."
    }
    return [pscustomobject]@{
        InstanceId = $device.InstanceId
        Status = $device.Status
        FriendlyName = $device.FriendlyName
        HardwareIds = $hardwareIds
        DriverInf = Get-DeviceProperty $device.InstanceId 'DriverInfPath'
        Provider = Get-DeviceProperty $device.InstanceId 'DriverProvider'
        Version = Get-DeviceProperty $device.InstanceId 'DriverVersion'
        Service = Get-DeviceProperty $device.InstanceId 'Service'
    }
}

function Get-SpacePilotState {
    $lcd = Get-ExactPresentDevice $mi00Id
    $inputUsb = Get-ExactPresentDevice $mi01UsbId
    $inputHid = Get-ExactPresentDevice $mi01HidId
    return [pscustomobject]@{
        Lcd = $lcd
        InputUsb = $inputUsb
        InputHid = $inputHid
        LcdWinUsb = $lcd.Status -eq 'OK' -and $lcd.Service -ieq 'WinUSB'
        InputMicrosoftHid = ($inputUsb.Status -eq 'OK' -and $inputHid.Status -eq 'OK' -and
            $inputUsb.DriverInf -ieq 'input.inf' -and $inputHid.DriverInf -ieq 'input.inf' -and
            $inputUsb.Provider -ieq 'Microsoft' -and $inputHid.Provider -ieq 'Microsoft')
    }
}

function Show-State($state) {
    Write-Host "LCD MI_00: $($state.Lcd.FriendlyName)"
    Write-Host "  $($state.Lcd.InstanceId)"
    Write-Host "  driver $($state.Lcd.DriverInf), provider $($state.Lcd.Provider), service $($state.Lcd.Service)"
    Write-Host "USB input MI_01: $($state.InputUsb.DriverInf), $($state.InputUsb.Provider), $($state.InputUsb.Status)"
    Write-Host "HID collection MI_01: $($state.InputHid.DriverInf), $($state.InputHid.Provider), $($state.InputHid.Status)"
    Write-Host "LCD WinUSB ready: $($state.LcdWinUsb)"
    Write-Host "Microsoft HID input ready: $($state.InputMicrosoftHid)"
}

function Assert-BundledZadig {
    if (-not (Test-Path -LiteralPath $zadigPath -PathType Leaf)) {
        throw "The verified Zadig utility is missing at $zadigPath. Use https://zadig.akeo.ie/ and follow LCD-setup.txt."
    }
    $stream = [System.IO.File]::OpenRead($zadigPath)
    $sha256 = [System.Security.Cryptography.SHA256]::Create()
    try {
        $actualHash = [BitConverter]::ToString($sha256.ComputeHash($stream)).Replace('-', '')
    } finally {
        $sha256.Dispose()
        $stream.Dispose()
    }
    if ($actualHash -ne $zadigHash) {
        throw 'Bundled Zadig has a different SHA-256. It will not be launched.'
    }
    # A Windows PowerShell process started from pwsh 7 can inherit PSModulePath
    # with the incompatible pwsh 7 Security module first. Pin this import to
    # the Windows PowerShell installation that is executing this helper.
    $securityModule = Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1'
    if (-not (Test-Path -LiteralPath $securityModule -PathType Leaf)) {
        throw 'The Windows PowerShell security module is unavailable. Zadig will not be launched.'
    }
    Import-Module -Name $securityModule -ErrorAction Stop
    $signature = Microsoft.PowerShell.Security\Get-AuthenticodeSignature -LiteralPath $zadigPath
    if ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.Subject -notmatch '(^|,\s*)CN=Akeo Consulting(,|$)') {
        throw 'Bundled Zadig does not have a valid Akeo Consulting signature. It will not be launched.'
    }
}

function Test-LcdConnected {
    $prefix = $mi00Id + '\'
    return [bool]@(Get-PnpDevice -PresentOnly | Where-Object {
        $_.InstanceId.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
    }).Count
}

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Assert-ExactLcdPackage($state) {
    if (-not $state.InputMicrosoftHid) {
        throw 'MI_01 is not on Microsoft input.inf. No LCD package will be removed.'
    }
    if (-not $state.LcdWinUsb) {
        throw 'MI_00 does not use WinUSB; there is no LCD WinUSB package to remove.'
    }
    if ($state.Lcd.Provider -notin @('libwdi', 'OpenSPMouse contributors')) {
        throw "MI_00 uses provider $($state.Lcd.Provider); this utility will not remove that package."
    }
    $inf = [string]$state.Lcd.DriverInf
    if ($inf -notmatch '^oem[0-9]+\.inf$') {
        throw "MI_00 uses $inf; only an exact third-party oemNNN.inf package can be removed."
    }
    $infPath = Join-Path $env:WINDIR "INF\$inf"
    if (-not (Test-Path -LiteralPath $infPath -PathType Leaf)) {
        throw "The currently bound INF is unavailable: $infPath"
    }
    $infText = Get-Content -LiteralPath $infPath -Raw
    $hardwareIds = @([regex]::Matches($infText,
        '(?i)VID_[0-9A-F]{4}&PID_[0-9A-F]{4}(?:&MI_[0-9A-F]{2})?') |
        ForEach-Object { $_.Value.ToUpperInvariant() } | Select-Object -Unique)
    if ($hardwareIds.Count -ne 1 -or $hardwareIds[0] -ne 'VID_046D&PID_C629&MI_00') {
        throw 'The driver INF contains a different or additional hardware ID. No package will be removed.'
    }
    $users = @(Get-CimInstance Win32_PnPSignedDriver -Filter "InfName = '$inf'")
    if ($users.Count -ne 1 -or
        $users[0].DeviceID -ine $state.Lcd.InstanceId) {
        throw 'The driver package is used by another device or its use cannot be verified. No package will be removed.'
    }
    return $inf
}

function Remove-ExactLcdPackage($state) {
    $inf = Assert-ExactLcdPackage $state
    Write-Host "Only $($state.Lcd.InstanceId) uses $inf ($($state.Lcd.Provider))."
    Write-Host 'Removing this package may leave MI_00 unbound until the old vendor installer is run or Windows selects another driver.'
    Write-Host 'MI_01 HID and unrelated driver packages will not be targeted. Zadig trust certificates are not removed because other devices may use them.'
    if ($ConfirmedByUninstaller) {
        Write-Host 'The uninstaller already confirmed driver removal. Proceeding after the exact-device audit.'
    } else {
        if ((Read-Host "Type REMOVE MI_00 to remove $inf, or press Enter to cancel") -cne 'REMOVE MI_00') {
            Write-Host 'No driver package was removed.'
            return $false
        }
    }
    $pnputil = Join-Path $env:WINDIR 'System32\pnputil.exe'
    & $pnputil /delete-driver $inf /uninstall
    if ($LASTEXITCODE -ne 0) {
        throw "Windows could not remove $inf (PnPUtil exit $LASTEXITCODE). Use Device Manager for exact MI_00 rollback."
    }
    Start-Sleep -Seconds 2
    $inputUsb = Get-ExactPresentDevice $mi01UsbId
    $inputHid = Get-ExactPresentDevice $mi01HidId
    if ($inputUsb.DriverInf -ine 'input.inf' -or $inputUsb.Provider -ine 'Microsoft' -or
        $inputHid.DriverInf -ine 'input.inf' -or $inputHid.Provider -ine 'Microsoft') {
        throw 'The MI_01 Microsoft HID check failed after package removal. Inspect Device Manager.'
    }
    Write-Host "$inf was removed. MI_01 remains on Microsoft HID. Replug the device, then reinstall the saved 3DxWare package if you want its LCD driver back."
    return $true
}

try {
    if ($ConfirmedByUninstaller -and $Action -ne 'Remove') {
        throw '-ConfirmedByUninstaller is valid only with -Action Remove.'
    }
    if (-not (Get-Command Get-PnpDevice -ErrorAction SilentlyContinue) -or
        -not (Get-Command Get-PnpDeviceProperty -ErrorAction SilentlyContinue)) {
        throw 'Windows PnP device commands are unavailable.'
    }

    if ($Action -eq 'CheckTool') {
        Assert-BundledZadig
        Write-Host 'The bundled Zadig executable has the expected SHA-256 and a valid Akeo Consulting signature. No driver was changed.'
        exit 0
    }

    if ($Action -eq 'Guide') {
        while (-not (Test-LcdConnected)) {
            Write-Host 'The SpacePilot Pro LCD interface (MI_00) is not connected.'
            Write-Host 'Plug in one SpacePilot Pro, wait for Windows to detect it, then retry.'
            Write-Host 'You can also run Configure SpacePilot Pro LCD from the Start menu later; no reinstall is needed.'
            if ((Read-Host 'Press Enter to retry, or type LATER to finish') -ieq 'LATER') {
                Write-Host 'LCD setup deferred. Six-axis and button profiles can still be used through MI_01 HID.'
                exit 0
            }
        }
    }

    if ($Action -eq 'Remove' -and -not (Test-IsAdministrator)) {
        $quotedScript = $PSCommandPath.Replace("'", "''")
        $command = "& '$quotedScript' -Action Remove"
        if ($ConfirmedByUninstaller) { $command += ' -ConfirmedByUninstaller' }
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
        $elevated = Start-Process -FilePath (Join-Path $env:WINDIR `
            'System32\WindowsPowerShell\v1.0\powershell.exe') -Verb RunAs `
            -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) `
            -Wait -PassThru
        exit $elevated.ExitCode
    }

    if ($Action -eq 'Rollback') {
        Write-Host 'OpenSPMouse does not remove or change a USB driver during application uninstall.'
        $snapshots = @(Get-ChildItem -LiteralPath $stateDirectory -Filter 'before-zadig-*.json' `
            -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
        if ($snapshots.Count -gt 0) {
            $previous = Get-Content -LiteralPath $snapshots[0].FullName -Raw | ConvertFrom-Json
            Write-Host "Recorded earlier MI_00 driver: $($previous.Lcd.DriverInf), provider $($previous.Lcd.Provider)."
        }
        Write-Host 'To restore a previous LCD binding, open Device Manager and select the exact USB\VID_046D&PID_C629&MI_00 child.'
        Write-Host 'Choose Update driver > Browse my computer > Let me pick, then choose the previous driver if offered.'
        Write-Host 'If Windows no longer offers it, reinstall the vendor package saved before switching. Never change MI_01 or the composite parent.'
        Write-Host 'Keep the external vendor backup; this utility never deletes driver packages or trust certificates.'
        if ((Read-Host 'Type OPEN to open Device Manager, or press Enter to finish') -eq 'OPEN') {
            Start-Process devmgmt.msc
        }
        exit 0
    }

    $state = Get-SpacePilotState
    Show-State $state

    if ($Action -eq 'Remove') {
        if (Remove-ExactLcdPackage $state) { exit 0 }
        exit 2
    }

    if ($Action -eq 'Status') { exit 0 }
    if ($Action -eq 'AuditRemoval') {
        $inf = Assert-ExactLcdPackage $state
        Write-Host "Read-only removal audit passed for $inf on exact MI_00. No driver was changed."
        exit 0
    }
    if ($Action -eq 'Verify') {
        if (-not ($state.LcdWinUsb -and $state.InputMicrosoftHid)) {
            throw 'Driver verification failed. Check the exact MI_00 binding and MI_01 HID children.'
        }
        Write-Host 'Both interfaces are correctly bound. Open OpenSPMouse to test an LCD frame and physical input.'
        exit 0
    }

    if (-not $state.InputMicrosoftHid) {
        throw 'MI_01 is not on Microsoft input.inf. Resolve the input driver before changing the LCD binding.'
    }
    if ($state.LcdWinUsb) {
        Write-Host 'The exact LCD child already uses WinUSB. No driver change is needed.'
        exit 0
    }
    Assert-BundledZadig
    New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null
    $snapshot = Join-Path $stateDirectory ("before-zadig-$(Get-Date -Format 'yyyyMMdd-HHmmss').json")
    $state | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $snapshot -Encoding UTF8
    Write-Host "Recorded the current binding at $snapshot. Keep your external vendor driver backup for rollback."
    Write-Host ''
    Write-Host 'Zadig is signed by Akeo Consulting, but it generates a locally signed driver package and adds its certificate to Windows trust stores.'
    Write-Host 'In Zadig: Options > List All Devices; select SpacePilot PRO LCM (Interface 0). Confirm USB ID 046D:C629:00.'
    Write-Host 'Choose WinUSB > Replace Driver. Do not select the composite parent or MI_01.'
    if ((Read-Host 'Type MI_00 to open Zadig, or press Enter to cancel') -cne 'MI_00') {
        Write-Host 'No driver change was requested.'
        exit 0
    }
    Start-Process -FilePath $zadigPath -Verb RunAs -Wait
    Start-Sleep -Seconds 2
    $after = Get-SpacePilotState
    Show-State $after
    if (-not ($after.LcdWinUsb -and $after.InputMicrosoftHid)) {
        throw 'Binding was not verified. Replug the SpacePilot Pro if requested, then run Verify from the Start menu.'
    }
    Write-Host 'Driver binding verified. Open OpenSPMouse to test the LCD and physical controls.'
    exit 0
} catch {
    Write-Host "LCD setup: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
