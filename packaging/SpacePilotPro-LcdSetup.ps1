[CmdletBinding()]
param(
    [ValidateSet('Status', 'Guide', 'Verify', 'CheckTool', 'AuditInbox', 'InstallInbox', 'ManualZadig', 'AuditRemoval', 'Remove', 'Rollback')]
    [string]$Action = 'Status',
    [switch]$ConfirmedByUninstaller,
    [switch]$FromInstaller
)

$ErrorActionPreference = 'Stop'
$mi00Id = 'USB\VID_046D&PID_C629&MI_00'
$mi01UsbId = 'USB\VID_046D&PID_C629&MI_01'
$mi01HidId = 'HID\VID_046D&PID_C629&MI_01'
$zadigHash = '4ECAA95DF3DA3621486A043AEF8B3050B8BAFE7C901402871E816229EF82039B'
$zadigPath = Join-Path $PSScriptRoot 'zadig-2.9.exe'
$inboxSource = Join-Path $PSScriptRoot 'WinUsbInboxBinding.cs'
$openSpMouseGuid = '{2e638c59-1885-4cae-8252-bd8a4397abbb}'
$stateDirectory = Join-Path $env:LOCALAPPDATA 'OpenSPMouse\driver-state'

# Native dialogs keep the installed guide usable when PowerShell runs hidden.
# MB_TOPMOST and MB_SETFOREGROUND keep them visible above the installer.
if (-not ('OpenSPMouseLcdDialog' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class OpenSPMouseLcdDialog {
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    public static extern int Show(IntPtr owner, string message, string title, uint flags);
}
'@
}

function Show-LcdDialog([string]$message, [uint32]$buttons, [uint32]$icon, [uint32]$defaultButton = 0) {
    $flags = [uint32](0x00040000 -bor 0x00010000 -bor $buttons -bor $icon -bor $defaultButton)
    return [OpenSPMouseLcdDialog]::Show([IntPtr]::Zero, $message, 'OpenSPMouse LCD setup', $flags)
}

function Show-LcdInfo([string]$message) {
    [void](Show-LcdDialog $message 0 0x40)
}

function Confirm-LcdAction([string]$message) {
    # Yes/No, warning icon, default to No.
    return (Show-LcdDialog $message 4 0x30 0x100) -eq 6
}

function Retry-LcdConnection {
    # Retry/Cancel, information icon, default to Cancel.
    $message = "The SpacePilot Pro LCD interface (MI_00) is not connected.`n`nConnect one SpacePilot Pro, wait for Windows to detect it, then choose Retry. Choose Cancel to set up the LCD later from the Start menu. No reinstall is needed."
    return (Show-LcdDialog $message 5 0x40 0x100) -eq 4
}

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

function Import-InboxBinding {
    if (-not (Test-Path -LiteralPath $inboxSource -PathType Leaf)) {
        throw "The automatic WinUSB helper is missing: $inboxSource"
    }
    if (-not ('OpenSPMouseWinUsbInboxBinding' -as [type])) {
        Add-Type -Path $inboxSource -ErrorAction Stop
    }
}

function Open-ExactLcdParameters([string]$instanceId, [bool]$writable) {
    if (-not $instanceId.StartsWith($mi00Id + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Refusing to open registry settings outside the exact MI_00 child.'
    }
    $devicePath = "SYSTEM\CurrentControlSet\Enum\$instanceId"
    $device = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($devicePath, $writable)
    if ($null -eq $device) { throw "The exact MI_00 registry key is unavailable: $devicePath" }
    try {
        if ($writable) { $key = $device.CreateSubKey('Device Parameters') }
        else { $key = $device.OpenSubKey('Device Parameters', $false) }
        if ($null -eq $key) { throw 'The exact MI_00 Device Parameters key is unavailable.' }
        return $key
    } finally { $device.Dispose() }
}

function Test-InboxOwnedBinding($state) {
    if (-not ($state.LcdWinUsb -and $state.Lcd.DriverInf -ieq 'winusb.inf' -and
        $state.Lcd.Provider -ieq 'Microsoft')) { return $false }
    try {
        $key = Open-ExactLcdParameters $state.Lcd.InstanceId $false
        try { return [int]$key.GetValue('OpenSPMouseInboxBinding', 0) -eq 1 }
        finally { $key.Dispose() }
    } catch { return $false }
}

function Test-InboxReady($state) {
    if (-not (Test-InboxOwnedBinding $state)) { return $false }
    return (Test-InboxRegistryConfig $state.Lcd.InstanceId)
}

function Test-InboxRegistryConfig([string]$instanceId) {
    $key = Open-ExactLcdParameters $instanceId $false
    try {
        $guids = @($key.GetValue('DeviceInterfaceGUIDs', [string[]]@()))
        return ([int]$key.GetValue('OpenSPMouseInboxBinding', 0) -eq 1 -and
            [bool]@($guids | Where-Object { $_ -ieq $openSpMouseGuid }).Count)
    } finally { $key.Dispose() }
}

function Test-OpenSPMouseSettingsRemain([string]$instanceId) {
    try {
        $key = Open-ExactLcdParameters $instanceId $false
        try {
            $guids = @($key.GetValue('DeviceInterfaceGUIDs', [string[]]@()))
            return ([int]$key.GetValue('OpenSPMouseInboxBinding', 0) -eq 1 -or
                [bool]@($guids | Where-Object { $_ -ieq $openSpMouseGuid }).Count)
        } finally { $key.Dispose() }
    } catch { return $false }
}

function Test-LcdInterfaceRegistered([string]$instanceId) {
    try {
        $key = Open-ExactLcdParameters $instanceId $false
        try {
            foreach ($name in @('DeviceInterfaceGUIDs', 'DeviceInterfaceGUID')) {
                foreach ($value in @($key.GetValue($name, [string[]]@()))) {
                    $parsed = [guid]::Empty
                    if ([guid]::TryParse([string]$value, [ref]$parsed)) { return $true }
                }
            }
        } finally { $key.Dispose() }
    } catch { }
    return $false
}

function Test-MicrosoftHidInput {
    $inputUsb = Get-ExactPresentDevice $mi01UsbId
    $inputHid = Get-ExactPresentDevice $mi01HidId
    return ($inputUsb.Status -eq 'OK' -and $inputHid.Status -eq 'OK' -and
        $inputUsb.DriverInf -ieq 'input.inf' -and $inputHid.DriverInf -ieq 'input.inf' -and
        $inputUsb.Provider -ieq 'Microsoft' -and $inputHid.Provider -ieq 'Microsoft')
}

function Add-OpenSPMouseInterfaceGuid([string]$instanceId) {
    $key = Open-ExactLcdParameters $instanceId $true
    try {
        $existing = @($key.GetValue('DeviceInterfaceGUIDs', [string[]]@()))
        $values = [System.Collections.Generic.List[string]]::new()
        foreach ($value in $existing) {
            if (-not [string]::IsNullOrWhiteSpace([string]$value) -and
                -not $values.Contains([string]$value)) { $values.Add([string]$value) }
        }
        if (-not ($values | Where-Object { $_ -ieq $openSpMouseGuid })) {
            $values.Add($openSpMouseGuid)
        }
        $key.SetValue('DeviceInterfaceGUIDs', [string[]]$values.ToArray(),
            [Microsoft.Win32.RegistryValueKind]::MultiString)
        $key.SetValue('OpenSPMouseInboxBinding', 1,
            [Microsoft.Win32.RegistryValueKind]::DWord)
    } finally { $key.Dispose() }
}

function Install-InboxBinding($state) {
    if (-not $state.InputMicrosoftHid) {
        throw 'MI_01 is not on Microsoft HID. The LCD driver will not be changed.'
    }
    $needReboot = $false
    if ($state.LcdWinUsb) {
        if (Test-InboxReady $state) { return 'Ready' }
        throw 'This WinUSB binding is not marked as a completed OpenSPMouse inbox setup. No driver or registry value was changed.'
    } else {
        Import-InboxBinding
        $audit = [OpenSPMouseWinUsbInboxBinding]::Audit($state.Lcd.InstanceId)
        Write-Host $audit
        New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null
        $snapshot = Join-Path $stateDirectory ("before-inbox-$(Get-Date -Format 'yyyyMMdd-HHmmss').json")
        $state | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $snapshot -Encoding UTF8
        Write-Host "Recorded the previous MI_00 binding at $snapshot."

        # Validate writable access before touching the driver. The marker is
        # written only after installation succeeds so an interrupted attempt
        # cannot claim ownership of a later, unrelated binding.
        $preflightKey = Open-ExactLcdParameters $state.Lcd.InstanceId $true
        $preflightKey.Dispose()
        $needReboot = [OpenSPMouseWinUsbInboxBinding]::Install($state.Lcd.InstanceId)
    }
    # Windows' documented manual path sets DeviceInterfaceGUIDs after the
    # driver load. If this write fails, immediately remove only the child we
    # just bound instead of leaving an undiscoverable WinUSB association.
    try {
        Add-OpenSPMouseInterfaceGuid $state.Lcd.InstanceId
        if (-not (Test-InboxRegistryConfig $state.Lcd.InstanceId)) {
            throw 'The display GUID or ownership marker was not readable after writing it.'
        }
    } catch {
        $configurationError = $_.Exception.Message
        $rollbackError = $null
        try {
            [void][OpenSPMouseWinUsbInboxBinding]::UninstallExactLcdChild($state.Lcd.InstanceId)
        } catch { $rollbackError = $_.Exception.Message }
        if ($null -eq $rollbackError) {
            throw "The inbox driver was installed but its display GUID could not be saved ($configurationError). The exact MI_00 child was removed to undo this attempt. Reconnect the device and use the manual LCD fallback if the problem repeats."
        }
        throw "The inbox driver was installed but its display GUID could not be saved ($configurationError). Exact MI_00 rollback also failed ($rollbackError). Use Device Manager on MI_00 or the manual LCD fallback; leave MI_01 unchanged."
    }
    if ($needReboot) {
        if (-not (Test-MicrosoftHidInput)) {
            throw 'MI_01 HID verification failed after installing WinUSB on MI_00.'
        }
        Show-LcdInfo 'Windows selected inbox WinUSB on the SpacePilot Pro LCD child, but a Windows restart is required before the LCD is ready. MI_01 remains on Microsoft HID.'
        return 'PendingRestart'
    }
    $pnputil = Join-Path $env:WINDIR 'System32\pnputil.exe'
    & $pnputil /restart-device $state.Lcd.InstanceId
    if ($LASTEXITCODE -ne 0) {
        if (-not (Test-MicrosoftHidInput)) {
            throw 'MI_01 HID verification failed after installing WinUSB on MI_00.'
        }
        Show-LcdInfo 'Windows selected inbox WinUSB on the LCD child, but could not restart it automatically. Unplug and reconnect the SpacePilot Pro to finish setup, then check Input and LCD in OpenSPMouse.'
        return 'PendingReplug'
    }
    $verified = $false
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try {
            $after = Get-SpacePilotState
            if ($after.LcdWinUsb -and $after.InputMicrosoftHid -and
                $after.Lcd.DriverInf -ieq 'winusb.inf' -and $after.Lcd.Provider -ieq 'Microsoft' -and
                (Test-InboxReady $after)) {
                $verified = $true
                break
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    if (-not $verified) {
        throw 'The inbox WinUSB binding did not verify. Reconnect the SpacePilot Pro, then run LCD setup again. MI_01 was not targeted.'
    }
    Write-Host 'Exact MI_00 uses Microsoft inbox WinUSB and both MI_01 children remain on Microsoft HID.'
    Show-LcdInfo 'The SpacePilot Pro LCD is ready. Windows inbox WinUSB is bound only to MI_00 and input remains on MI_01 HID. OpenSPMouse should show the LCD page.'
    return 'Ready'
}

function Remove-InboxBinding($state) {
    if (-not $state.InputMicrosoftHid -or -not (Test-InboxOwnedBinding $state)) {
        throw 'The inbox WinUSB binding is not marked as owned by OpenSPMouse. No device will be removed.'
    }
    if (-not $ConfirmedByUninstaller) {
        $message = "Remove OpenSPMouse's inbox WinUSB binding from this exact SpacePilot Pro LCD child?`n`n$($state.Lcd.InstanceId)`n`nWindows will rediscover the display after reconnecting. MI_01 HID and Windows winusb.inf will remain installed."
        if (-not (Confirm-LcdAction $message)) { return $false }
    }
    Import-InboxBinding
    $needReboot = [OpenSPMouseWinUsbInboxBinding]::UninstallExactLcdChild($state.Lcd.InstanceId)
    $inputVerified = $false
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try {
            $inputUsb = Get-ExactPresentDevice $mi01UsbId
            $inputHid = Get-ExactPresentDevice $mi01HidId
            if ($inputUsb.DriverInf -ieq 'input.inf' -and $inputUsb.Provider -ieq 'Microsoft' -and
                $inputHid.DriverInf -ieq 'input.inf' -and $inputHid.Provider -ieq 'Microsoft') {
                $inputVerified = $true
                break
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    if (-not $inputVerified) {
        throw 'MI_01 Microsoft HID verification failed after LCD child removal. Inspect Device Manager.'
    }
    $remaining = @(Get-PnpDevice -PresentOnly | Where-Object {
        $_.InstanceId -ieq $state.Lcd.InstanceId
    })
    if ($remaining.Count -gt 0 -and
        (Test-OpenSPMouseSettingsRemain $state.Lcd.InstanceId)) {
        if ($needReboot) {
            Show-LcdInfo 'Windows accepted removal of the app-owned MI_00 child, but a restart is required to clear its remaining device settings. MI_01 remains on Microsoft HID.'
            return 'PendingRestart'
        }
        throw 'OpenSPMouse MI_00 settings remain after device removal. Reconnect the SpacePilot Pro and check Device Manager.'
    }
    if ($needReboot) {
        Show-LcdInfo 'Windows accepted removal of the app-owned MI_00 child, but a restart is required before the result is final. MI_01 remains on Microsoft HID.'
        return 'PendingRestart'
    }
    $otherWinUsb = $remaining.Count -gt 0 -and
        (Get-DeviceProperty $state.Lcd.InstanceId 'Service') -ieq 'WinUSB'
    if ($otherWinUsb) {
        Show-LcdInfo 'The OpenSPMouse-owned MI_00 binding was removed. Windows selected another existing WinUSB binding for the LCD. Remove that separate binding in Device Manager if you want the legacy LCD package to take over. MI_01 remains on Microsoft HID.'
    } else {
        Show-LcdInfo 'The OpenSPMouse-owned LCD binding was removed. Unplug and reconnect the SpacePilot Pro so Windows can select a saved vendor driver, or reinstall the vendor package. MI_01 remains on Microsoft HID.'
    }
    return 'Removed'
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
        $message = "Remove the WinUSB driver package $inf from the exact SpacePilot Pro LCD child (MI_00)?`n`n$($state.Lcd.InstanceId)`n`nThe package is used by no other installed device. MI_01 HID, vendor drivers, and Zadig certificates will stay in place. Windows may leave the LCD unbound until you reinstall the previous driver."
        if (-not (Confirm-LcdAction $message)) {
            Write-Host 'No driver package was removed.'
            return 'Cancelled'
        }
    }
    $pnputil = Join-Path $env:WINDIR 'System32\pnputil.exe'
    $pnputilOutput = & $pnputil /delete-driver $inf /uninstall
    $pnputilExit = $LASTEXITCODE
    foreach ($line in $pnputilOutput) { Write-Host $line }
    if ($pnputilExit -notin @(0, 3010)) {
        throw "Windows could not remove $inf (PnPUtil exit $pnputilExit). Use Device Manager for exact MI_00 rollback."
    }
    $inputVerified = $false
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try {
            if (Test-MicrosoftHidInput) {
                $inputVerified = $true
                break
            }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    if (-not $inputVerified) {
        throw 'The MI_01 Microsoft HID check failed after package removal. Inspect Device Manager.'
    }
    if ($pnputilExit -eq 3010) {
        Write-Host "$inf removal was accepted. Windows requires a restart to finish it; MI_01 remains on Microsoft HID."
        Show-LcdInfo "Windows accepted removal of $inf from the exact MI_00 child, but a restart is required. MI_01 remains on Microsoft HID. Restart Windows, then run the OpenSPMouse uninstaller again."
        return 'PendingRestart'
    }
    Write-Host "$inf was removed. MI_01 remains on Microsoft HID. Replug the device, then reinstall the saved 3DxWare package if you want its LCD driver back."
    Show-LcdInfo "$inf was removed from MI_00. MI_01 remains on Microsoft HID. Replug the SpacePilot Pro, then reinstall your saved 3DxWare package if you want its LCD driver back."
    return 'Removed'
}

try {
    if ($ConfirmedByUninstaller -and $Action -ne 'Remove') {
        throw '-ConfirmedByUninstaller is valid only with -Action Remove.'
    }
    if ($FromInstaller -and $Action -ne 'Guide') {
        throw '-FromInstaller is valid only with -Action Guide.'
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
            if (-not (Retry-LcdConnection)) {
                Write-Host 'LCD setup deferred. Six-axis and button profiles can still be used through MI_01 HID.'
                exit 0
            }
        }
    }

    if ($Action -in @('Remove', 'InstallInbox') -and -not (Test-IsAdministrator)) {
        $quotedScript = $PSCommandPath.Replace("'", "''")
        $command = "& '$quotedScript' -Action $Action"
        if ($ConfirmedByUninstaller) { $command += ' -ConfirmedByUninstaller' }
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
        $elevated = Start-Process -FilePath (Join-Path $env:WINDIR `
            'System32\WindowsPowerShell\v1.0\powershell.exe') -Verb RunAs `
            -ArgumentList @('-NoProfile', '-WindowStyle', 'Hidden', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) `
            -WindowStyle Hidden `
            -Wait -PassThru
        exit $elevated.ExitCode
    }

    if ($Action -eq 'Rollback') {
        Write-Host 'OpenSPMouse can remove an app-owned exact MI_00 binding during interactive uninstall.'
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
        $message = "Open Device Manager to restore the exact SpacePilot Pro LCD child (MI_00)?`n`nChoose Update driver > Browse my computer > Let me pick, or reinstall the saved vendor package. Leave MI_01 HID and the composite parent unchanged."
        if (Confirm-LcdAction $message) {
            Start-Process devmgmt.msc
        }
        exit 0
    }

    $state = Get-SpacePilotState
    Show-State $state

    if ($Action -eq 'Remove') {
        if (-not $state.LcdWinUsb) {
            Write-Host 'MI_00 already has no WinUSB binding. There is no LCD driver to remove.'
            exit 0
        }
        if (Test-InboxOwnedBinding $state) {
            $result = Remove-InboxBinding $state
            if ($result -eq 'Removed') { exit 0 }
            if ($result -eq 'PendingRestart') { exit 3 }
            exit 2
        }
        if ($state.Lcd.DriverInf -ieq 'winusb.inf' -and $state.Lcd.Provider -ieq 'Microsoft') {
            Show-LcdInfo 'This MI_00 Microsoft WinUSB binding was present before OpenSPMouse setup. It will be kept during uninstall. MI_01 HID is unchanged.'
            exit 0
        }
        $result = Remove-ExactLcdPackage $state
        if ($result -eq 'Removed') { exit 0 }
        if ($result -eq 'PendingRestart') { exit 3 }
        exit 2
    }

    if ($Action -eq 'Status') { exit 0 }
    if ($Action -eq 'AuditInbox') {
        if (-not $state.InputMicrosoftHid) { throw 'MI_01 is not on Microsoft HID.' }
        Import-InboxBinding
        Write-Host ([OpenSPMouseWinUsbInboxBinding]::Audit($state.Lcd.InstanceId))
        exit 0
    }
    if ($Action -eq 'InstallInbox') {
        $result = Install-InboxBinding $state
        if ($result -eq 'Ready') { exit 0 }
        if ($result -eq 'PendingRestart') { exit 3 }
        if ($result -eq 'PendingReplug') { exit 4 }
        throw "Unexpected inbox setup result: $result"
    }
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
        if ($Action -eq 'Guide') {
            if (Test-LcdInterfaceRegistered $state.Lcd.InstanceId) {
                if (-not $FromInstaller) {
                    Show-LcdInfo 'The SpacePilot Pro LCD already uses WinUSB and has a registered display interface. No driver change is needed. OpenSPMouse can now show the LCD function page.'
                }
            } else {
                Show-LcdInfo 'The SpacePilot Pro LCD already uses WinUSB, but no display interface GUID is registered. OpenSPMouse may show LCD unavailable. This pre-existing binding will not be changed automatically; use the manual fallback or configure the exact MI_00 interface in Device Manager.'
            }
        }
        exit 0
    }
    if ($Action -eq 'Guide') {
        Import-InboxBinding
        Write-Host ([OpenSPMouseWinUsbInboxBinding]::Audit($state.Lcd.InstanceId))
        $message = "Configure the SpacePilot Pro LCD with Windows' built-in WinUSB driver?`n`nOnly USB\VID_046D&PID_C629&MI_00 will change. The six-axis and buttons on MI_01 remain on Microsoft HID. Windows will request administrator approval once. No Zadig selection or PowerShell typing is needed."
        if (-not (Confirm-LcdAction $message)) {
            Write-Host 'LCD setup deferred. Use Configure SpacePilot Pro LCD from the Start menu later.'
            exit 0
        }
        $quotedScript = $PSCommandPath.Replace("'", "''")
        $command = "& '$quotedScript' -Action InstallInbox"
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
        $elevated = Start-Process -FilePath (Join-Path $env:WINDIR `
            'System32\WindowsPowerShell\v1.0\powershell.exe') -Verb RunAs `
            -ArgumentList @('-NoProfile', '-WindowStyle', 'Hidden', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) `
            -WindowStyle Hidden -Wait -PassThru
        exit $elevated.ExitCode
    }

    # Explicit fallback only. Automatic setup never silently launches Zadig.
    Assert-BundledZadig
    New-Item -ItemType Directory -Path $stateDirectory -Force | Out-Null
    $snapshot = Join-Path $stateDirectory ("before-zadig-$(Get-Date -Format 'yyyyMMdd-HHmmss').json")
    $state | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $snapshot -Encoding UTF8
    Write-Host "Recorded the current binding at $snapshot. Keep your external vendor driver backup for rollback."
    Write-Host ''
    Write-Host 'Zadig is signed by Akeo Consulting, but it generates a locally signed driver package and adds its certificate to Windows trust stores.'
    Write-Host 'In Zadig: Options > List All Devices; select SpacePilot PRO LCM (Interface 0). Confirm USB ID 046D:C629:00.'
    Write-Host 'Choose WinUSB > Replace Driver. Do not select the composite parent or MI_01.'
    Show-LcdInfo "Zadig will open now. In Zadig, choose Options > List All Devices and select SpacePilot PRO LCM (Interface 0). Confirm USB ID 046D:C629:00, choose WinUSB, then Replace Driver. Do not select MI_01 or the composite parent. Zadig may request administrator approval and adds a locally signed driver certificate."
    Start-Process -FilePath $zadigPath -Verb RunAs -Wait
    Start-Sleep -Seconds 2
    $after = Get-SpacePilotState
    Show-State $after
    if (-not ($after.LcdWinUsb -and $after.InputMicrosoftHid)) {
        throw 'Binding was not verified. Replug the SpacePilot Pro if requested, then run Configure SpacePilot Pro LCD again from the Start menu.'
    }
    Write-Host 'Driver binding verified. Open OpenSPMouse to test the LCD and physical controls.'
    Show-LcdInfo 'The LCD is now bound to WinUSB and MI_01 remains on Microsoft HID. Open OpenSPMouse to test the LCD and physical controls.'
    exit 0
} catch {
    Write-Host "LCD setup: $($_.Exception.Message)" -ForegroundColor Red
    if ($Action -in @('Guide', 'InstallInbox', 'ManualZadig', 'Remove', 'Rollback')) {
        [void](Show-LcdDialog "LCD setup could not complete:`n`n$($_.Exception.Message)`n`nNo other USB driver will be changed by this helper." 0 0x10)
    }
    exit 1
}
