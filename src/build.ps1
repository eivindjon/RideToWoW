$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$winmd = Join-Path $env:WINDIR 'System32\WinMetadata'
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName
$references = @(
    'System.Windows.Forms.dll',
    'System.Drawing.dll',
    (Join-Path $framework 'System.Runtime.WindowsRuntime.dll'),
    (Join-Path $framework 'System.Runtime.dll'),
    (Join-Path $framework 'System.Runtime.InteropServices.WindowsRuntime.dll'),
    (Join-Path $winmd 'Windows.Devices.winmd'),
    (Join-Path $winmd 'Windows.Foundation.winmd'),
    (Join-Path $winmd 'Windows.Storage.winmd')
) | ForEach-Object { "/reference:$_" }
$binary = Join-Path $PSScriptRoot 'RideToWoW.exe'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 "/out:$binary" @references @sources
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
