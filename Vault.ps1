# AsterDesk administrative storage helper. Only operates on the selected VHDX image.
param(
    [Parameter(Mandatory=$true)][ValidateSet('Create','Unlock','Lock','SafeLock','Verify','Preflight','Adopt')][string]$Action,
    [Parameter(Mandatory=$true)][string]$Image,
    [Parameter(Mandatory=$true)][ValidatePattern('^[D-Z]$')][string]$Letter,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9a-f]{32}$')][string]$VaultId,
    [ValidateRange(4,256)][int]$SizeGB = 16,
    [string]$StatusPath,
    [int]$SessionOwnerPid = 0,
    [long]$SessionOwnerStart = 0
)
$ErrorActionPreference = 'Stop'
$mount = "${Letter}:"
$root = "$mount\"
$marker = [IO.Path]::Combine($root, '.aster-vault-id') # Do not resolve the unmounted drive through a PSDrive provider.
$created = $false
$attachedByUs = $false
$script:CurrentPhase = "Starting"

function Report([string]$Phase,[string]$Message,[int]$Percent=-1,[string]$State="Working") {
    $script:CurrentPhase = $Phase
    Write-Host ("[" + $Phase + "] " + $Message)
    if ([string]::IsNullOrWhiteSpace($StatusPath)) { return }
    $json = @{Phase=$Phase; Message=$Message; Percent=$Percent; State=$State; ImageCreated=$created} | ConvertTo-Json -Compress
    for ($attempt=0;$attempt -lt 12;$attempt++) {
        try {
            # Append a complete record rather than File.Replace with a null backup path.
            [IO.File]::AppendAllText($StatusPath,($json+[Environment]::NewLine),[Text.Encoding]::UTF8)
            return
        } catch {
            if ($attempt -eq 11) { Write-Host ("Status update unavailable: " + $_.Exception.Message) -ForegroundColor Yellow; if ($State -eq "SessionReady") { throw } }
            else { Start-Sleep -Milliseconds 100 }
        }
    }
}

function Assert-NewImage {
    if ([IO.File]::Exists($Image) -or [IO.Directory]::Exists($Image)) { throw "The selected path already exists. AsterDesk never overwrites a virtual disk." }
    $parent = [IO.Path]::GetDirectoryName($Image)
    if (-not [IO.Directory]::Exists($parent)) { throw "The destination folder is not accessible to the elevated helper. Choose a local drive (not a mapped network drive)." }
    $destination = New-Object System.IO.DriveInfo -ArgumentList ([IO.Path]::GetPathRoot($Image))
    if (-not $destination.IsReady -or $destination.DriveType -ne [IO.DriveType]::Fixed) { throw "Choose an accessible local HDD or SSD." }
    if ($destination.DriveFormat -notin @("NTFS","ReFS")) { throw "The destination volume must use NTFS or ReFS." }
    if ($destination.AvailableFreeSpace -lt ($SizeGB * 1GB + 256MB)) { throw ("Insufficient free space. A fixed " + $SizeGB + " GiB vault needs that much free space plus a small allowance.") }
    if (([IO.DriveInfo]::GetDrives() | Where-Object { $_.Name -eq $root }) -or (Get-PSDrive -Name $Letter -ErrorAction SilentlyContinue)) { throw "The private drive letter is already in use." }
}


# Use the native manage-bde interactive password prompt: no plaintext password
# is supplied on the command line, in a script variable or in a status report.
function Invoke-Bde([string[]]$Arguments) {
    & "$env:WINDIR\System32\manage-bde.exe" @Arguments
    if ($LASTEXITCODE -ne 0) { throw ("manage-bde failed (exit " + $LASTEXITCODE + "). See the administrator console.") }
}
function Get-AsterDisk {
    $im = Get-DiskImage -ImagePath $Image -ErrorAction Stop
    if (-not $im.Attached) { throw 'The selected image is not attached.' }
    for ($attempt=0;$attempt -lt 12;$attempt++) {
        $disks = @($im | Get-Disk -ErrorAction SilentlyContinue)
        if ($disks.Count -eq 1 -and $null -ne $disks[0]) { return $disks[0] }
        if ($disks.Count -gt 1) { throw 'Image resolves to more than one virtual disk.' }
        Start-Sleep -Milliseconds 500
    }
    throw 'The attached image did not resolve to a virtual disk in time.' 
}
function Attach-Aster {
    $im = Get-DiskImage -ImagePath $Image -ErrorAction Stop
    if (-not $im.Attached) {
        Mount-DiskImage -ImagePath $Image -StorageType VHDX -Access ReadWrite -NoDriveLetter -ErrorAction Stop | Out-Null
        $script:attachedByUs = $true
    }
    return (Get-AsterDisk)
}
function Get-AsterPartition($disk) {
    $parts = @(Get-Partition -DiskNumber $disk.Number | Where-Object {$_.Size -gt 1GB -and $_.Type -ne 'Reserved'})
    if ($parts.Count -ne 1) { throw 'Expected exactly one data partition in this vault.' }
    return $parts[0]
}
function Select-AsterLetter($partition) {
    $other = @(Get-Partition -DriveLetter $Letter -ErrorAction SilentlyContinue)
    if ($other.Count -gt 0 -and ($other[0].DiskNumber -ne $partition.DiskNumber -or $other[0].PartitionNumber -ne $partition.PartitionNumber)) {
        throw "Drive $mount belongs to another disk. Free that letter and retry."
    }
    if ($partition.DriveLetter -ne $Letter) {
        if (Get-PSDrive -Name $Letter -ErrorAction SilentlyContinue) { throw "Drive $mount is already in use." }
        Set-Partition -DiskNumber $partition.DiskNumber -PartitionNumber $partition.PartitionNumber -NewDriveLetter $Letter
    }
    $check = Get-Partition -DriveLetter $Letter
    if ($check.DiskNumber -ne $partition.DiskNumber -or $check.PartitionNumber -ne $partition.PartitionNumber) { throw 'Drive identity check failed.' }
}
function Get-AsterBitLocker {
    $last = $null
    for ($attempt=0;$attempt -lt 6;$attempt++) {
        try {
            $b = Get-BitLockerVolume -MountPoint $mount -ErrorAction Stop
            if (@($b).Count -ne 1 -or $null -eq $b) { throw 'Could not identify one BitLocker volume.' }
            return $b
        } catch { $last = $_.Exception.Message; if ($attempt -lt 5) { Start-Sleep -Seconds 2 } }
    }
    throw ("BitLocker status could not be queried: " + $last)
}
function Assert-AdoptIdentity {
    $disk = Get-AsterDisk
    $part = Get-AsterPartition $disk
    if ($disk.PartitionStyle -ne 'GPT' -or [Math]::Abs([double]$disk.Size - ($SizeGB * 1GB)) -gt 128MB -or $part.DriveLetter -ne $Letter) { throw 'Existing image capacity, partition type, or drive letter does not match the saved vault configuration.' }
}
function Assert-AdoptLabel {
    $volume = Get-Volume -DriveLetter $Letter -ErrorAction Stop
    $fs = [string]$volume.FileSystem
    if ([string]::IsNullOrWhiteSpace($fs)) { $fs = [string]$volume.FileSystemType }
    if ($volume.FileSystemLabel -ne 'AsterVault' -or $fs -ne 'NTFS') { throw 'Existing volume label/filesystem is not AsterVault NTFS. Refusing adoption.' }
    if ([IO.File]::Exists($marker)) { Assert-Marker }
}
function Initialize-VaultFolders {
    # Never replace an existing marker of a different vault.
    if ([IO.File]::Exists($marker)) { Assert-Marker }
    foreach ($name in @('Files','Shell','Sandbox')) {
        $folder = [IO.Path]::Combine($root,$name)
        if ([IO.File]::Exists($folder)) { throw ('A file conflicts with required AsterDesk folder: ' + $name) }
        if ([IO.Directory]::Exists($folder) -and (([IO.File]::GetAttributes($folder) -band [IO.FileAttributes]::ReparsePoint) -ne 0)) { throw 'A required vault folder is a reparse point.' }
        [IO.Directory]::CreateDirectory($folder) | Out-Null
    }
    if (-not [IO.File]::Exists($marker)) {
        # CreateNew guarantees a marker is not overwritten.
        $idBytes = [Text.Encoding]::ASCII.GetBytes($VaultId)
        $stream = [IO.File]::Open($marker,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try { $stream.Write($idBytes,0,$idBytes.Length) } finally { $stream.Dispose() }
    }
    Assert-Marker
}
function Get-HostProtectionSummary {
    try {
        $system = Get-BitLockerVolume -MountPoint $env:SystemDrive -ErrorAction Stop
        return ("Host Windows drive protection: " + $system.ProtectionStatus + ".")
    } catch { return "Host Windows drive encryption could not be checked." }
}
function Assert-Ready {
    $b = Get-AsterBitLocker
    if ($b.EncryptionPercentage -ne 100 -or [string]$b.VolumeStatus -ne 'FullyEncrypted' -or [string]$b.ProtectionStatus -ne 'On' -or [string]$b.EncryptionMethod -ne 'XtsAes256' -or [string]$b.LockStatus -ne 'Unlocked') {
        throw 'The vault is not fully encrypted, protected, unlocked and using XTS-AES-256. Do not store private files yet.'
    }
    if ($b.AutoUnlockEnabled) { throw 'Automatic unlocking is enabled. Disable it manually before using this vault.' }
    $keys = @($b.KeyProtector | ForEach-Object { [string]$_.KeyProtectorType })
    if ($keys.Count -ne 1 -or $keys[0] -ne 'Password') {
        throw 'The volume has unexpected BitLocker protectors. Review them in Manage BitLocker before using it.'
    }
}
function Assert-Marker {
    if (-not [IO.File]::Exists($marker)) { throw 'AsterDesk vault identity marker is missing.' }
    if ([IO.File]::ReadAllText($marker).Trim() -ne $VaultId) { throw 'Vault identity marker does not match.' }
}
function Lock-Aster([switch]$Force) {
    Report 'Locking storage' 'Checking selected VHDX and requesting a verified BitLocker lock.'
    Set-Location -LiteralPath $env:SystemRoot
    [Environment]::CurrentDirectory = $env:SystemRoot
    if (!(Test-Path -LiteralPath $Image -PathType Leaf)) { throw 'Vault image is missing; its locked state cannot be verified.' }
    $im = Get-DiskImage -ImagePath $Image
    if ($im.Attached) {
        $disk = Get-AsterDisk
        $part = Get-AsterPartition $disk
        if ($part.DriveLetter -ne $Letter) { throw 'Unexpected drive letter; refusing to lock another disk.' }
        $b = Get-AsterBitLocker
        if ([string]$b.LockStatus -eq 'Unlocked') {
            Assert-Marker
            if ($b.EncryptionPercentage -ne 100 -or [string]$b.ProtectionStatus -ne 'On') { throw 'BitLocker state is not fully protected.' }
            # A deliberate lock signal selects forced BitLocker locking after the UI
            # has drained its operations and verified the sandbox has stopped.
            # A lost owner or uncertain process shutdown selects the one-shot safe path.
            Assert-Ready
            Assert-Marker
            if ($Force) {
                Report 'Locking storage' 'Requesting forced BitLocker lock of the verified vault. Open writes may be lost.'
                Invoke-Bde @('-lock',$mount,'-ForceDismount')
            } else {
                Report 'Locking storage' 'Application shutdown was not confirmed; requesting a single non-forced lock.'
                Invoke-Bde @('-lock',$mount)
            }
        }
        if ([string](Get-AsterBitLocker).LockStatus -ne 'Locked') { throw 'BitLocker did not confirm that the volume is locked.' }
        Dismount-DiskImage -ImagePath $Image -ErrorAction Stop
    }
    if ((Get-DiskImage -ImagePath $Image).Attached) { throw 'Volume still attached.' }
    Report 'Detached' 'Verified that the selected vault image is detached.' 100 'Done'
}
function Complete-Open([string]$Message) {
    if ($SessionOwnerPid -le 0 -or $SessionOwnerStart -le 0 -or [string]::IsNullOrWhiteSpace($StatusPath)) {
        Report 'Vault ready' $Message 100 'Done'
        return
    }
    # This elevated process accepts only a presence signal to lock the exact
    # already-verified image. No command, path, password or code is read from it.
    $request = [IO.Path]::Combine([IO.Path]::GetDirectoryName($StatusPath),'lock.request')
    $safeRequest = [IO.Path]::Combine([IO.Path]::GetDirectoryName($StatusPath),'safe-lock.request')
    if ([IO.File]::Exists($request) -or [IO.File]::Exists($safeRequest)) { throw 'Unexpected pre-existing lock request.' }
    try {
        Add-Type -Namespace AsterSession -Name Console -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern System.IntPtr GetConsoleWindow();
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr hWnd, int nCmdShow);
'@
        $h = [AsterSession.Console]::GetConsoleWindow()
        if ($h -ne [IntPtr]::Zero) { [AsterSession.Console]::ShowWindow($h,0) | Out-Null }
    } catch { Write-Host 'Could not hide the session console; leave this window running until lock.' }
    Report 'Vault ready' $Message 100 'SessionReady'
    while (-not [IO.File]::Exists($request) -and -not [IO.File]::Exists($safeRequest)) {
        $sameOwner = $false
        try {
            $owner = Get-Process -Id $SessionOwnerPid -ErrorAction SilentlyContinue
            $sameOwner = $null -ne $owner -and $owner.StartTime.ToUniversalTime().Ticks -eq $SessionOwnerStart
        } catch {}
        if (-not $sameOwner) { break }
        Start-Sleep -Milliseconds 250
    }
    # Never force solely because the owner disappeared. Only an explicit normal
    # lock signal from the live session enables the force path. Safe wins if both exist.
    if ([IO.File]::Exists($request) -and -not [IO.File]::Exists($safeRequest)) { Lock-Aster -Force } else { Lock-Aster }
}
try {
    Report 'Initializing' 'Checking the helper and requested image path.'
    $Image = [IO.Path]::GetFullPath($Image)
    if ([IO.Path]::GetExtension($Image) -ine '.vhdx') { throw 'Only VHDX vault images are supported.' }
    if ($Image.Length -lt 4 -or $Image[1] -ne ':' -or $Image[2] -ne '\' -or $Image.Substring(2).Contains(':') -or -not [IO.Path]::IsPathRooted($Image) -or $Image.Contains([char]34) -or $Image.Contains([char]10) -or $Image.Contains([char]13)) { throw 'Invalid path.' }
    $principal = New-Object Security.Principal.WindowsPrincipal -ArgumentList ([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'The storage helper requires administrator permission.' }
    Report 'Prerequisites' 'Checking Windows Storage and BitLocker components.'
    Import-Module Storage -ErrorAction Stop
    Import-Module BitLocker -DisableNameChecking -ErrorAction Stop
    foreach ($cmd in @('Get-DiskImage','Mount-DiskImage','Dismount-DiskImage','Get-BitLockerVolume','Get-Partition','Get-Volume','Get-Disk','Set-Partition','New-Partition','Initialize-Disk','Format-Volume','manage-bde.exe','diskpart.exe')) {
        if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) { throw ("Required Windows command is missing: " + $cmd) }
    }

    switch ($Action) {
        'Preflight' {
            Assert-NewImage
            Report 'Preflight passed' ('Windows components, destination, capacity and free drive letter are available. ' + (Get-HostProtectionSummary)) 100 'Done'
            exit 0
        }
        'Create' {
            Report 'Destination checks' 'Checking free space, destination and private drive letter.'
            Assert-NewImage
            Report 'Creating image' ("Allocating the fixed " + $SizeGB + " GiB VHDX. This may take several minutes.")
            $tmp = Join-Path $env:TEMP ("aster-disk-" + [Guid]::NewGuid().ToString('N') + '.txt')
            try {
                $commands = @("create vdisk file=`"$Image`" maximum=$($SizeGB*1024) type=fixed",'exit')
                if ([Text.Encoding]::ASCII.GetString([Text.Encoding]::ASCII.GetBytes($Image)) -ceq $Image) {
                    $commands | Set-Content -LiteralPath $tmp -Encoding ASCII
                } else { $commands | Set-Content -LiteralPath $tmp -Encoding Unicode }
                $diskpartOutput = (& "$env:WINDIR\System32\diskpart.exe" /s $tmp 2>&1 | Out-String).Trim()
                $diskpartExit = $LASTEXITCODE
                Write-Host $diskpartOutput
                if ($diskpartExit -ne 0 -or -not [IO.File]::Exists($Image)) { throw ("DiskPart did not create the image (exit " + $diskpartExit + "). " + $diskpartOutput) }
                $created = $true
            } finally { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }
            Report 'Preparing virtual disk' 'Attaching the newly created image and checking its identity.'
            $disk = Attach-Aster
            if ($disk.PartitionStyle -ne 'RAW') { throw 'New image is not raw; refusing to initialize an existing disk.' }
            if ($disk.IsOffline) { throw 'The new VHDX is offline. Check Windows Disk Management.' }
            Initialize-Disk -Number $disk.Number -PartitionStyle GPT
            $part = New-Partition -DiskNumber $disk.Number -UseMaximumSize -DriveLetter $Letter
            Select-AsterLetter $part
            Report 'Formatting' 'Formatting only the verified virtual disk partition.'
            Format-Volume -DriveLetter $Letter -FileSystem NTFS -NewFileSystemLabel 'AsterVault' -Confirm:$false | Out-Null
            Report 'Password required' 'Enter and confirm a strong, unique password in the administrator window (at least 16 characters recommended). There is no automatic recovery key.'
            Invoke-Bde @('-on',$mount,'-em','xts_aes256','-password')
            Report 'Starting encryption' 'Native BitLocker encryption requested. Waiting for full-volume conversion.'
            do {
                $b = Get-AsterBitLocker
                Report 'Encrypting vault' ("Full-volume encryption: " + $b.EncryptionPercentage + "%") ([int]$b.EncryptionPercentage)
                Write-Progress -Activity 'Encrypting entire vault' -Status "$($b.EncryptionPercentage)% complete" -PercentComplete ([int]$b.EncryptionPercentage)
                if ($b.VolumeStatus -eq 'EncryptionPaused') { throw 'Encryption paused; resume in Manage BitLocker.' }
                if ($b.VolumeStatus -ne 'FullyEncrypted' -and $b.VolumeStatus -ne 'EncryptionInProgress') { throw "Unexpected volume state: $($b.VolumeStatus)" }
                if ($b.EncryptionPercentage -lt 100) { Start-Sleep -Seconds 3 }
            } until ($b.EncryptionPercentage -eq 100 -and $b.VolumeStatus -eq 'FullyEncrypted')
            Report 'Verifying encryption' 'Verifying encryption, password protector, protection state and no auto-unlock.'
            Assert-Ready
            Initialize-VaultFolders
            Complete-Open 'Full encryption and vault identity verified.'
        }
        'Adopt' {
            Report 'Recover existing vault' 'Checking only the previously selected VHDX. This does not create, format or re-encrypt a disk.'
            if (-not [IO.File]::Exists($Image)) { throw 'The existing image was not found.' }
            $disk = Attach-Aster
            $part = Get-AsterPartition $disk
            Select-AsterLetter $part
            Assert-AdoptIdentity
            $b = Get-AsterBitLocker
            if ([string]$b.LockStatus -eq 'Unlocked') {
                # Verify BEFORE locking or writing to the existing volume.
                Assert-Ready
                Assert-AdoptLabel
                Report 'Verify password' 'The volume is fully encrypted. Locking it briefly to verify your password.'
                Invoke-Bde @('-lock',$mount)
                if ([string](Get-AsterBitLocker).LockStatus -ne 'Locked') { throw 'Could not confirm the non-forced volume lock.' }
            } elseif ([string]$b.LockStatus -ne 'Locked') { throw 'The existing volume lock state is not recognized.' }
            Report 'Password required' 'Enter the existing BitLocker password in the administrator window.'
            Invoke-Bde @('-unlock',$mount,'-password')
            Assert-AdoptIdentity
            Assert-Ready
            Assert-AdoptLabel
            Report 'Finishing setup' 'Full encryption, password protection, identity and no auto-unlock verified. Initializing AsterDesk folders.'
            Initialize-VaultFolders
            Complete-Open 'Existing encrypted vault recovered and verified. No disk was recreated.'
        }
        'Unlock' {
            Report 'Attaching vault' 'Attaching the selected encrypted VHDX.'
            if (!(Test-Path -LiteralPath $Image -PathType Leaf)) { throw 'Vault image was not found.' }
            $disk = Attach-Aster
            $part = Get-AsterPartition $disk
            Select-AsterLetter $part
            $b = Get-AsterBitLocker
            if ([string]$b.LockStatus -eq 'Locked') {
                Report 'Password required' 'Enter the vault password in the administrator PowerShell window.'
                Invoke-Bde @('-unlock',$mount,'-password')
            } else {
                throw 'The image was already unlocked. Lock it first, then unlock with your passphrase.'
            }
            Assert-Ready
            Assert-Marker
            Complete-Open 'Vault encryption and identity verified.'
        }
        'Verify' {
            $disk = Get-AsterDisk
            $part = Get-AsterPartition $disk
            if ($part.DriveLetter -ne $Letter) { throw 'Vault is not on the expected drive letter.' }
            Assert-Ready
            Assert-Marker
            Report 'Vault verified' ('Vault is fully encrypted and its identity has been verified. ' + (Get-HostProtectionSummary)) 100 'Done'
        }
        'Lock' { Lock-Aster -Force }
        'SafeLock' { Lock-Aster }
    }
    exit 0
} catch {
    $failurePhase = $script:CurrentPhase
    $failure = $_.Exception.Message
    $failureLine = $_.InvocationInfo.ScriptLineNumber
    Write-Host "Operation did not complete: $failure" -ForegroundColor Red
    # Never automatically force a dismount or delete an image after a failed operation.
    # Failed unlock attempts must not leave our newly attached image accessible.
    if ($Action -eq 'Unlock' -and $attachedByUs) {
        try {
            $disk = Get-AsterDisk
            $part = Get-AsterPartition $disk
            if ($part.DriveLetter -eq $Letter) {
                $b = Get-AsterBitLocker
                if ([string]$b.LockStatus -eq 'Unlocked') { Invoke-Bde @('-lock',$mount) }
                if ([string](Get-AsterBitLocker).LockStatus -eq 'Locked') { Dismount-DiskImage -ImagePath $Image -ErrorAction Stop }
            }
        } catch { Write-Host 'WARNING: Could not confirm the failed attempt is locked. Inspect Manage BitLocker and Disk Management.' -ForegroundColor Red }
    }
    if ($Action -eq 'Create' -and $created) { Write-Host 'The incomplete image was preserved; do not put private files in it.' }
    Report $failurePhase ($failure + ' [Vault.ps1 line ' + $failureLine + ']') -1 'Failed'
    if ($Action -notin @('Lock','SafeLock') -and $failurePhase -notin @('Locking storage','Detached')) { Write-Host 'AsterDesk also shows this error. Press Enter to close this window.' -ForegroundColor Yellow; try { if ('AsterSession.Console' -as [type]) { [AsterSession.Console]::ShowWindow([AsterSession.Console]::GetConsoleWindow(),5) | Out-Null }; Read-Host | Out-Null } catch {} }
    exit 1
}
