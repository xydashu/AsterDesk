# Tests the actual Lock-Aster function with mocked storage operations only.
# No real vault, drive, administrator consent, BitLocker or Sandboxie is used.
$ErrorActionPreference = 'Stop'
$oldCwd = [Environment]::CurrentDirectory
try {
    $tokens = $null
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'Vault.ps1'),[ref]$tokens,[ref]$errors)
    if ($errors.Count -ne 0) { throw 'Vault.ps1 parse failure.' }
    $definitions = @($ast.FindAll({param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq 'Lock-Aster'},$true))
    if ($definitions.Count -ne 1) { throw 'Could not resolve the unique lock function.' }
    # Define only the isolated function; never execute the main storage script.
    . ([scriptblock]::Create($definitions[0].Extent.Text))
    $Image = 'MOCK-IMAGE.vhdx'
    $Letter = 'V'
    $mount = 'V:'
    function Test-Path { param($LiteralPath,$PathType) return $true }
    function Set-Location { param($LiteralPath) }
    function Get-DiskImage { param($ImagePath) return [pscustomobject]@{Attached=$script:attached} }
    function Get-AsterDisk { return [pscustomobject]@{Number=12345} }
    function Get-AsterPartition { param($Disk) return [pscustomobject]@{DriveLetter=$script:actualLetter} }
    function Get-AsterBitLocker {
        return [pscustomobject]@{LockStatus=$script:lockStatus;EncryptionPercentage=100;ProtectionStatus='On'}
    }
    function Assert-Marker { if($script:mode -eq 'BadMarker') { throw 'Mock identity mismatch.' } }
    function Assert-Ready { if($script:mode -eq 'BadEncryption') { throw 'Mock encryption mismatch.' } }
    function Report {
        param($Phase,$Message,$Percent=-1,$State='Working')
        $script:terminal=$Phase
    }
    function Invoke-Bde {
        param([string[]]$Arguments)
        $script:calls.Add(($Arguments -join ' '))
        if($script:mode -eq 'Refused') { throw 'Mock BitLocker refused access.' }
        if($script:mode -ne 'NoLock'){ $script:lockStatus='Locked' }
    }
    function Dismount-DiskImage {
        [CmdletBinding()]param($ImagePath)
        $script:dismounts++
        if($script:mode -ne 'NoDetach'){ $script:attached=$false }
    }
    function Reset-Mock {
        param([string]$Mode='Ok')
        $script:mode=$Mode; $script:attached=$true; $script:lockStatus='Unlocked'
        $script:actualLetter='V'; $script:dismounts=0; $script:terminal=''
        $script:calls=New-Object 'System.Collections.Generic.List[string]'
    }
    function Assert-Test { param([bool]$Condition,[string]$Message) if(!$Condition){throw $Message} }
    Reset-Mock
    Lock-Aster -Force
    Assert-Test ($script:calls.Count -eq 1 -and $script:calls[0] -eq '-lock V: -ForceDismount' -and $script:dismounts -eq 1 -and !$script:attached -and $script:terminal -eq 'Detached') 'Forced route did not lock and verify exactly once.'
    Write-Host 'PASS: forced lock, one request, verified detachment.'
    Reset-Mock
    Lock-Aster
    Assert-Test ($script:calls.Count -eq 1 -and $script:calls[0] -eq '-lock V:' -and $script:dismounts -eq 1 -and !$script:attached) 'Safe lock unexpectedly selected force.'
    Write-Host 'PASS: safe route never forces.'
    foreach($mode in @('BadMarker','BadEncryption','Refused','NoLock','NoDetach')){
        Reset-Mock $mode
        $failed=$false
        try { Lock-Aster -Force } catch { $failed=$true }
        Assert-Test ($failed -and $script:terminal -ne 'Detached' -and $script:calls.Count -le 1) "Failure incorrectly claimed success: $mode"
        if($mode -in @('BadMarker','BadEncryption')){ Assert-Test ($script:calls.Count -eq 0) 'Invalid identity reached BitLocker.' }
        if($mode -ne 'NoDetach'){ Assert-Test ($script:dismounts -eq 0) 'Dismount attempted before verified lock.' }
        Write-Host "PASS: failed closed for $mode."
    }
    Reset-Mock
    $script:actualLetter='W'
    $failed=$false
    try { Lock-Aster -Force } catch { $failed=$true }
    Assert-Test ($failed -and $script:calls.Count -eq 0 -and $script:dismounts -eq 0) 'Wrong drive was not rejected.'
    Write-Host 'PASS: wrong drive rejected.'
    Reset-Mock
    $script:attached=$false
    Lock-Aster -Force
    Assert-Test ($script:calls.Count -eq 0 -and $script:dismounts -eq 0 -and $script:terminal -eq 'Detached') 'Already detached image was unnecessarily acted on.'
    Write-Host 'PASS: already detached image handled idempotently.'
    Write-Host 'Mocked lock routing passed. No real storage operations executed.'
    exit 0
} catch {
    Write-Host ("Lock routing test failed: " + $_.Exception.Message) -ForegroundColor Red
    exit 1
} finally {
    [Environment]::CurrentDirectory = $oldCwd
}
