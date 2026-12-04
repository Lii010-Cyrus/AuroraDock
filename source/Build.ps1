param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot '..\build'),
    [string] $QaSource
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw '.NET Framework x64 compiler was not found.'
}

$destination = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$name = 'AuroraDock'
$options = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+',
    '/langversion:5', '/codepage:65001', '/r:System.dll', '/r:System.Core.dll',
    '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Runtime.Serialization.dll',
    '/r:System.Xml.dll', '/r:Microsoft.CSharp.dll',
    "/win32manifest:$(Join-Path $PSScriptRoot 'app.manifest')",
    "/win32icon:$(Join-Path $PSScriptRoot 'AuroraDock.ico')")

$sources = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | ForEach-Object FullName)
if ($QaSource) {
    $name = 'AuroraDock.QA'
    $options += '/define:DOCK_TEST'
    $options += 'UIAutomationClient.dll','UIAutomationTypes.dll','WindowsBase.dll' | ForEach-Object {
        "/r:$(Join-Path $framework (Join-Path 'WPF' $_))"
    }
    $sources += (Resolve-Path -LiteralPath $QaSource).Path
}

$exe = Join-Path $destination "$name.exe"
& $compiler @options '/main:AuroraDock.Program' "/out:$exe" @sources
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit code $LASTEXITCODE)." }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'AuroraDock.exe.config') -Destination "$exe.config" -Force
$guard = Join-Path $destination 'AuroraDock.Guard.exe'
& $compiler @options '/main:AuroraDock.TaskbarGuardProgram' "/out:$guard" @sources
if ($LASTEXITCODE -ne 0) { throw "Taskbar guard compilation failed (exit code $LASTEXITCODE)." }
Get-Item -LiteralPath $exe,$guard | Select-Object FullName, Length
