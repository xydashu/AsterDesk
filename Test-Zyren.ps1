# Non-destructive smoke test. No real vault access.
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::Combine([IO.Path]::GetTempPath(), "AsterZyrenTest-" + [Guid]::NewGuid().ToString('N'))

try {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $assembly = [Reflection.Assembly]::LoadFrom([IO.Path]::Combine($PSScriptRoot, 'AsterDesk.exe'))
    $brand = $assembly.GetManifestResourceStream('AsterDesk.BrandIcon.png')

    if ($null -eq $brand -or $brand.Length -lt 1024) {
        throw 'Missing embedded AsterDesk icon.'
    }

    $brand.Dispose()
    Write-Host 'PASS: AsterDesk branding resource embedded.'

    $type = $assembly.GetType('AsterDesk.Shell', $true)
    $flags = [Reflection.BindingFlags]'NonPublic,Static'
    $create = $type.GetMethod('CreateZip', $flags)
    $extract = $type.GetMethod('ExtractZip', $flags)

    [IO.Directory]::CreateDirectory($root) | Out-Null

    $source = [IO.Path]::Combine($root, 'source')
    $archive = [IO.Path]::Combine($root, 'test.zip')
    $output = [IO.Path]::Combine($root, 'output')

    [IO.Directory]::CreateDirectory([IO.Path]::Combine($source, 'empty')) | Out-Null
    [IO.File]::WriteAllText([IO.Path]::Combine($source, 'hello.txt'), 'Zyren smoke test')

    $create.Invoke($null, [object[]]@($root, [string[]]@($source), $archive)) | Out-Null
    $extract.Invoke($null, [object[]]@($root, $archive, $output)) | Out-Null

    if ([IO.File]::ReadAllText([IO.Path]::Combine($output, 'source\hello.txt')) -ne 'Zyren smoke test') {
        throw 'ZIP round-trip mismatch.'
    }

    if (-not [IO.Directory]::Exists([IO.Path]::Combine($output, 'source\empty'))) {
        throw 'Empty directory lost.'
    }

    Write-Host 'PASS: ZIP round trip and empty folder.'

    $bad = [IO.Path]::Combine($root, 'bad.zip')
    $badOutput = [IO.Path]::Combine($root, 'bad-output')
    $z = [IO.Compression.ZipFile]::Open($bad, [IO.Compression.ZipArchiveMode]::Create)

    try {
        $null = $z.CreateEntry('../outside.txt')
    } finally {
        $z.Dispose()
    }

    $failed = $false

    try {
        $extract.Invoke($null, [object[]]@($root, $bad, $badOutput)) | Out-Null
    } catch {
        if ($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw }
        $failed = $true
    }

    if (-not $failed -or [IO.File]::Exists([IO.Path]::Combine($root, 'outside.txt')) -or [IO.Directory]::Exists($badOutput)) {
        throw 'Unsafe ZIP did not fail closed.'
    }

    Write-Host 'PASS: path traversal rejected.'

    $failed = $false

    try {
        $extract.Invoke($null, [object[]]@($root, $archive, $output)) | Out-Null
    } catch {
        if ($_.Exception.GetBaseException() -isnot [IO.IOException]) { throw }
        $failed = $true
    }

    if (-not $failed) {
        throw 'Existing folder was accepted.'
    }

    Write-Host 'PASS: overwrite refused.'
    Write-Host 'Smoke test passed. No real vault or sandbox accessed.'
    exit 0

} catch {
    Write-Host ("Test failed: " + $_.Exception.ToString()) -ForegroundColor Red
    exit 1
} finally {
    if ([IO.Directory]::Exists($root)) {
        [IO.Directory]::Delete($root, $true)
    }
}
