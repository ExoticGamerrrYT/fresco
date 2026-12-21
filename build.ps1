<#
.SYNOPSIS
    Builds dist\Fresco.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
    Nothing is downloaded or installed: no SDK, no NuGet, no Visual Studio.

.PARAMETER Test
    After building, runs the read-only self-test and writes dist\selftest.txt.
#>
param([switch]$Test, [string]$OutDir)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw "C# compiler not found at $csc (.NET Framework 4.x is part of Windows 10/11)." }

$out = if ($OutDir) { $OutDir } else { Join-Path $root 'dist' }
New-Item -ItemType Directory -Force -Path $out | Out-Null

$refs = @(
    "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll",
    "$fw\System.Xaml.dll", 'System.dll', 'System.Core.dll', 'System.Xml.dll',
    'System.Runtime.Serialization.dll', 'Microsoft.CSharp.dll', 'System.Windows.Forms.dll'
) | ForEach-Object { "/reference:$_" }

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$resources = Get-ChildItem (Join-Path $root 'src\ui') -Filter *.xaml | ForEach-Object { "/resource:$($_.FullName),Fresco.ui.$($_.Name)" }

$cscArgs = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001',
          "/out:$out\Fresco.exe",
          "/win32icon:$root\assets\fresco.ico",
          "/win32manifest:$root\assets\app.manifest") + $refs + $resources + $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
$size = [math]::Round((Get-Item "$out\Fresco.exe").Length / 1KB)
Write-Host "Built dist\Fresco.exe ($size KB)" -ForegroundColor Green

if ($Test) {
    $report = Join-Path $out 'selftest.txt'
    # The exe asks for admin; the read-only self-test does not need it, so skip the UAC prompt.
    $env:__COMPAT_LAYER = 'RunAsInvoker'
    $p = Start-Process "$out\Fresco.exe" -ArgumentList '--selftest', "`"$report`"" -Wait -PassThru
    Get-Content $report -Tail 1
    if ($p.ExitCode -ne 0) { throw "Self-test reported problems, see $report" }
}
