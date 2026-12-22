$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$outputDir = Join-Path $projectRoot "dist-native"
$outputExe = Join-Path $outputDir "SpongeDynamicWallpaper2.exe"
$compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "找不到 csc.exe: $compiler"
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

& $compiler `
    /nologo `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    /out:$outputExe `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    (Join-Path $PSScriptRoot "Program.cs")

if ($LASTEXITCODE -ne 0) {
    throw "构建失败，csc.exe 退出代码: $LASTEXITCODE"
}

Get-Item -LiteralPath $outputExe
