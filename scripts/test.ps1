[CmdletBinding()]
param(
    # Show small preview overlays on the current desktop. No input is sent.
    [switch]$Desktop
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src'
$tests = Join-Path $root 'tests'
$output = Join-Path $root 'build\tests'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw 'The 64-bit .NET Framework C# compiler is required.'
}
New-Item -ItemType Directory -Path $output -Force | Out-Null

function Invoke-HoldReturnTest {
    param([string]$Name, [string[]]$Sources)
    $exe = Join-Path $output "$Name.exe"
    $harness = Join-Path $tests "$Name.cs"
    & $csc /nologo /platform:x64 /target:exe /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll "/main:RightEnter.$Name" "/out:$exe" @Sources $harness
    if ($LASTEXITCODE -ne 0) { throw "$Name compilation failed." }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw "$Name checks failed." }
}

Invoke-HoldReturnTest -Name 'Integrity' -Sources @((Join-Path $src 'Art.cs'))
if ($Desktop) {
    $sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | ForEach-Object { $_.FullName })
    Invoke-HoldReturnTest -Name 'Smoke' -Sources $sources
}
