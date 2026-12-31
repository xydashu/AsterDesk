# Optional non-destructive smoke test: synthetic files in a disposable temp folder, no vault access.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ("AsterZyrenTest-" + [Guid]::NewGuid().ToString('N'))
try {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $assembly = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'AsterDesk.exe'))
    $brand = $assembly.GetManifestResourceStream('AsterDesk.BrandIcon.png')
    if ($null -eq $brand -or $brand.Length -lt 1024) { throw 'Missing embedded AsterDesk icon.' }
    $brand.Dispose()
    Write-Host 'PASS: AsterDesk branding resource embedded in the Windows executable.'
    $type = $assembly.GetType('AsterDesk.Shell', $true)
    $flags = [Reflection.BindingFlags]'NonPublic,Static'
    $create = $type.GetMethod('CreateZip', $flags)
    $extract = $type.GetMethod('ExtractZip', $flags)
    [IO.Directory]::CreateDirectory($root) | Out-Null
    $source = Join-Path $root 'source'
    [IO.Directory]::CreateDirectory((Join-Path $source 'empty')) | Out-Null
    [IO.File]::WriteAllText((Join-Path $source 'hello.txt'), 'Zyren smoke test')
    $archive = Join-Path $root 'test.zip'
    $output = Join-Path $root 'output'
    $create.Invoke($null, [object[]]@($root, [string[]]@($source), $archive)) | Out-Null
    $extract.Invoke($null, [object[]]@($root, $archive, $output)) | Out-Null
    if ([IO.File]::ReadAllText((Join-Path $output 'source\hello.txt')) -ne 'Zyren smoke test') { throw 'ZIP round-trip mismatch.' }
    if (-not [IO.Directory]::Exists((Join-Path $output 'source\empty'))) { throw 'Empty directory lost.' }
    Write-Host 'PASS: ZIP round trip and empty folder.'
    $bad = Join-Path $root 'bad.zip'
    $z = [IO.Compression.ZipFile]::Open($bad, [IO.Compression.ZipArchiveMode]::Create)
    try { $null = $z.CreateEntry('../outside.txt') } finally { $z.Dispose() }
    $failed = $false
    try { $extract.Invoke($null, [object[]]@($root, $bad, (Join-Path $root 'bad-output'))) | Out-Null } catch { $failed = $true }
    if (-not $failed -or [IO.File]::Exists((Join-Path $root 'outside.txt')) -or [IO.Directory]::Exists((Join-Path $root 'bad-output'))) { throw 'Unsafe ZIP did not fail closed.' }
    Write-Host 'PASS: path traversal rejected.'
    $failed = $false
    try { $extract.Invoke($null, [object[]]@($root, $archive, $output)) | Out-Null } catch { $failed = $true }
    if (-not $failed) { throw 'Existing folder was accepted.' }
    Write-Host 'PASS: overwrite refused.'
    Write-Host 'Smoke test passed. No real vault or sandbox was accessed.'
    exit 0
} catch {
    Write-Host ("Test failed: " + $_.Exception.ToString()) -ForegroundColor Red
    exit 1
} finally {
    if ([IO.Directory]::Exists($root)) { [IO.Directory]::Delete($root, $true) }
}
