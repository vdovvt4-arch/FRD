<#
.SYNOPSIS
Builds FRD.exe from SDK\frd-desktop-app\ using the built-in .NET Framework 4.x C# compiler (csc.exe).
Copyright (c) 2026 Forde_Reter (https://github.com/vdovvt32-hub)
#>
[CmdletBinding()]
param(
    [string]$OutExe = ''
)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutExe) { $OutExe = Join-Path $root 'FRD.exe' }
$srcDir = Join-Path $root 'SDK\frd-desktop-app'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpfDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'

if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw "csc.exe not found at $csc"
}

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:x64',
    "/out:$OutExe",
    "/win32icon:$(Join-Path $srcDir 'FRD.ico')",
    "/resource:$(Join-Path $srcDir 'FrdTheme.xaml'),FrdApp.FrdTheme.xaml",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\WindowsBase.dll",
    '/r:System.Xaml.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    (Join-Path $srcDir 'FrdBackend.cs'),
    (Join-Path $srcDir 'FrdUpdater.cs'),
    (Join-Path $srcDir 'FrdMainWindow.cs')
)

Write-Host "[BUILD] Compiling FRD.exe -> $OutExe"
& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}
$sha = (Get-FileHash -LiteralPath $OutExe -Algorithm SHA256).Hash.ToUpperInvariant()
Write-Host "[OK] Built $OutExe (SHA-256: $sha)"
