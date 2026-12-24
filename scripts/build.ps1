[CmdletBinding()]
param([switch]$Package)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src'
$out = Join-Path $root 'build'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw 'Install the x64 .NET Framework 4.8 runtime with the C# compiler.'
}
New-Item -ItemType Directory -Path $out -Force | Out-Null
$exe = Join-Path $out 'HoldReturn.exe'
$icon = Join-Path $src 'HoldReturn.ico'
$files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
& $csc /nologo /platform:x64 /target:winexe /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll "/win32icon:$icon" "/out:$exe" @files
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Output "Built $exe"
if ($Package) {
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    $zip = Join-Path $dist 'HoldReturn-win-x64.zip'
    $readme = Join-Path $root 'docs\QuickStart.txt'
    Compress-Archive -LiteralPath $exe,$readme -DestinationPath $zip -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  HoldReturn-win-x64.zip" | Set-Content -Encoding ASCII -LiteralPath (Join-Path $dist 'SHA256SUMS.txt')
    Write-Output "Packaged $zip"
}
