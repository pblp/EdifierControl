$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fx "WPF"
$outDir = Join-Path $root "bin"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$out = Join-Path $outDir "EdifierControl.exe"
$sources = Get-ChildItem (Join-Path $root "src") -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 /out:$out `
  /r:"$wpf\PresentationFramework.dll" `
  /r:"$wpf\PresentationCore.dll" `
  /r:"$wpf\WindowsBase.dll" `
  /r:"$fx\System.Xaml.dll" `
  /r:"$fx\System.Windows.Forms.dll" `
  /r:"$fx\System.Drawing.dll" `
  /r:"$fx\System.Management.dll" `
  /r:"$fx\System.dll" `
  /r:"$fx\System.Core.dll" `
  $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Output "Built $out"
