# FanTuner 打包脚本：Release 构建并输出到仓库外层 releases 目录，按打包时间保留历史版本。
# 用法: .\scripts\package.ps1
#       .\scripts\package.ps1 -SelfContained:$false   # 依赖本机 .NET 8 运行时（体积更小）

param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [bool]$SelfContained = $true,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$Project = Join-Path $RepoRoot "src\FanTuner.Presentation\FanTuner.Presentation.csproj"
$ReleasesRoot = Join-Path (Split-Path $RepoRoot -Parent) "releases"

$stamp = Get-Date -Format "yyyy-MM-dd_HH-mm-ss"
$version = "unknown"
try {
    $xml = [xml](Get-Content $Project)
    $version = $xml.Project.PropertyGroup.Version | Select-Object -First 1
    if (-not $version) { $version = "0.0.0" }
} catch {
    $version = "0.0.0"
}

$folderName = "FanTuner_v${version}_${stamp}"
$outDir = Join-Path $ReleasesRoot $folderName

Write-Host "==> FanTuner 打包" -ForegroundColor Cyan
Write-Host "    版本: $version"
Write-Host "    输出: $outDir"

$running = Get-Process -Name "FanTuner.Presentation" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "    正在结束运行中的 FanTuner..." -ForegroundColor Yellow
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

if (-not $SkipBuild) {
    Write-Host "==> dotnet publish ($Configuration, $Runtime, SelfContained=$SelfContained)..." -ForegroundColor Cyan
    $publishArgs = @(
        "publish", $Project,
        "-c", $Configuration,
        "-r", $Runtime,
        "--self-contained", ($SelfContained.ToString().ToLower()),
        "-p:PublishReadyToRun=true",
        "-o", $outDir
    )
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish 失败，退出码 $LASTEXITCODE"
    }
} else {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

$gitHash = ""
try {
    Push-Location $RepoRoot
    $gitHash = (git rev-parse --short HEAD 2>$null)
    Pop-Location
} catch {
    Pop-Location -ErrorAction SilentlyContinue
}

$info = @"
FanTuner 构建信息
================
应用版本: $version
打包时间: $(Get-Date -Format "yyyy-MM-dd HH:mm:ss")
配置:     $Configuration
运行时:   $Runtime
自包含:   $SelfContained
Git:      $(if ($gitHash) { $gitHash } else { "N/A" })
输出目录: $outDir

运行: 以管理员身份执行 FanTuner.Presentation.exe
"@

$info | Out-File -FilePath (Join-Path $outDir "BUILD_INFO.txt") -Encoding utf8

# 便于快速找到最新包：releases/latest 指向本次目录（目录联接）
$latestLink = Join-Path $ReleasesRoot "latest"
if (Test-Path $latestLink) {
    Remove-Item $latestLink -Force -Recurse -ErrorAction SilentlyContinue
}
try {
    cmd /c mklink /J "`"$latestLink`"" "`"$outDir`"" | Out-Null
} catch {
    Write-Host "    提示: 无法创建 latest 联接，可忽略" -ForegroundColor DarkYellow
}

Write-Host ""
Write-Host "==> 打包完成" -ForegroundColor Green
Write-Host "    $outDir"
Write-Host "    历史版本目录: $ReleasesRoot"
Write-Host ""
