$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$release = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\output\2.1.0'))
[IO.Directory]::CreateDirectory($release) | Out-Null
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Select-Object -ExpandProperty FullName
& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$PSScriptRoot\DUDMAN.ico" "/out:$release\DUDMAN.exe" $sources
if ($LASTEXITCODE -ne 0) {throw 'DUDMAN build failed.'}
