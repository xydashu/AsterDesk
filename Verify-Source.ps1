# Run with Windows PowerShell 5.1; syntax validation only, no elevation or storage changes.
$ErrorActionPreference = 'Stop'
try {
    $path = [IO.Path]::Combine($PSScriptRoot,'Vault.ps1')
    $tokens = $null
    $parseErrors = $null
    $null = [System.Management.Automation.Language.Parser]::ParseFile($path,[ref]$tokens,[ref]$parseErrors)
    if ($parseErrors.Count -gt 0) {
        foreach($err in $parseErrors){Write-Host ("Vault.ps1 line " + $err.Extent.StartLineNumber + ": " + $err.Message) -ForegroundColor Red}
        exit 1
    }
    Write-Host 'Vault.ps1: Windows PowerShell parser passed.'
    exit 0
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
