$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $PSScriptRoot "build.ps1"
$builtExe = Join-Path $projectRoot "dist-native\SpongeDynamicWallpaper2.exe"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\海绵动态壁纸2.0"
$installedExe = Join-Path $installDir "海绵动态壁纸2.0.exe"
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"

& $buildScript | Out-Null
if (-not (Test-Path -LiteralPath $builtExe)) {
    throw "构建产物不存在: $builtExe"
}

New-Item -ItemType Directory -Force -Path $installDir | Out-Null

$runningApp = Get-Process -ErrorAction SilentlyContinue | Where-Object {
    try {
        $_.Path -eq $installedExe
    }
    catch {
        $false
    }
}

if ($runningApp) {
    $runningApp | Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

Copy-Item -LiteralPath $builtExe -Destination $installedExe -Force

New-ItemProperty -Path $runKey -Name "海绵动态壁纸2.0" -PropertyType String -Value ('"' + $installedExe + '"') -Force | Out-Null

Start-Process -FilePath $installedExe -WindowStyle Hidden

[pscustomobject]@{
    InstalledExe = $installedExe
    StartupValue = (Get-ItemProperty $runKey)."海绵动态壁纸2.0"
}
