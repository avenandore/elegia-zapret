$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (-not (Test-Path -LiteralPath .\Elegia.ico)) {
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Elegia.ico'), [Convert]::FromBase64String((Get-Content -LiteralPath .\Elegia.ico.b64 -Raw).Trim()))
}
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /win32manifest:ElegiaZapret.manifest /win32icon:Elegia.ico '/out:Elegia Zapret.exe' /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:System.ServiceProcess.dll ZapretGui.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
