$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "未找到 .NET Framework 编译器: $csc"
}

$src = Join-Path $PSScriptRoot "Program.cs"
$out = Join-Path $PSScriptRoot "MechrevoAutoBatteryMode.exe"

Write-Host "正在编译 $src ..."
& $csc /nologo /target:winexe /optimize+ /out:$out `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $src

if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码: $LASTEXITCODE"
}

Write-Host "编译成功: $out ($((Get-Item $out).Length) bytes)"
