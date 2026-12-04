param(
    [Parameter(Mandatory)] [string] $InnoCompiler,
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$compiler = (Resolve-Path -LiteralPath $InnoCompiler).ProviderPath
$build = Join-Path $PSScriptRoot 'build'
$destination = [IO.Path]::GetFullPath($OutputDirectory)

& (Join-Path $PSScriptRoot 'source\Build.ps1') -OutputDirectory $build
& $compiler "/DBuildDirectory=$build" "/O$destination" (Join-Path $PSScriptRoot 'installer\AuroraDock.iss')
if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed (exit code $LASTEXITCODE)." }
