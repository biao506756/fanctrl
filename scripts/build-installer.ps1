# FanTuner 安装包构建：先 publish，再用 Inno Setup 生成可自选安装目录的 Setup.exe
# 用法: .\scripts\build-installer.ps1
#       .\scripts\build-installer.ps1 -SelfContained:$false

param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [bool]$SelfContained = $true,
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"

function Find-InnoCompiler {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    foreach ($path in $candidates) {
        if (Test-Path $path) { return $path }
    }
    return $null
}

function Ensure-InnoSetup {
    $iscc = Find-InnoCompiler
    if ($iscc) { return $iscc }

    Write-Host "==> 未检测到 Inno Setup 6，正在通过 winget 安装..." -ForegroundColor Yellow
    winget install --id JRSoftware.InnoSetup -e --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup 安装失败。请手动安装: https://jrsoftware.org/isdl.php"
    }

    $iscc = Find-InnoCompiler
    if (-not $iscc) {
        throw "Inno Setup 已安装但未找到 ISCC.exe，请重新打开终端后再试。"
    }
    return $iscc
}

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$Project = Join-Path $RepoRoot "src\FanTuner.Presentation\FanTuner.Presentation.csproj"
$IssFile = Join-Path $RepoRoot "installer\FanTuner.iss"
$StagingDir = Join-Path $RepoRoot "installer\staging"
$ReleasesRoot = Join-Path (Split-Path $RepoRoot -Parent) "releases"

$stamp = Get-Date -Format "yyyy-MM-dd_HH-mm-ss"
$version = "0.0.0"
try {
    $xml = [xml](Get-Content $Project)
    $version = $xml.Project.PropertyGroup.Version | Select-Object -First 1
    if (-not $version) { $version = "0.0.0" }
} catch {
    $version = "0.0.0"
}

$setupBaseName = "FanTuner_Setup_v${version}_${stamp}"
$setupOutDir = Join-Path $env:TEMP "FanTuner-installer-$stamp"

Write-Host "==> FanTuner 安装包构建" -ForegroundColor Cyan
Write-Host "    版本: $version"
Write-Host "    暂存: $StagingDir"

$running = Get-Process -Name "FanTuner.Presentation" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "    正在结束运行中的 FanTuner..." -ForegroundColor Yellow
    $running | Stop-Process -Force
    Start-Sleep -Seconds 1
}

if (-not $SkipPublish) {
    if (Test-Path $StagingDir) {
        Remove-Item $StagingDir -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $StagingDir | Out-Null

    Write-Host "==> dotnet publish ($Configuration, $Runtime, SelfContained=$SelfContained)..." -ForegroundColor Cyan
    $publishArgs = @(
        "publish", $Project,
        "-c", $Configuration,
        "-r", $Runtime,
        "--self-contained", ($SelfContained.ToString().ToLower()),
        "-p:PublishReadyToRun=true",
        "-o", $StagingDir
    )
    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish 失败，退出码 $LASTEXITCODE"
    }
} elseif (-not (Test-Path (Join-Path $StagingDir "FanTuner.Presentation.exe"))) {
    throw "SkipPublish 已指定但 staging 目录缺少 FanTuner.Presentation.exe"
}

New-Item -ItemType Directory -Force -Path $setupOutDir | Out-Null
New-Item -ItemType Directory -Force -Path $ReleasesRoot | Out-Null

$iscc = Ensure-InnoSetup
Write-Host "==> Inno Setup 编译安装包..." -ForegroundColor Cyan
Write-Host "    $iscc"

$isccArgs = @(
    $IssFile,
    "/DMyAppVersion=$version",
    "/DStagingDir=$StagingDir",
    "/DOutputDir=$setupOutDir",
    "/DOutputBaseName=$setupBaseName"
)
& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) {
    throw "Inno Setup 编译失败，退出码 $LASTEXITCODE"
}

$builtSetup = Join-Path $setupOutDir "$setupBaseName.exe"
if (-not (Test-Path $builtSetup)) {
    throw "未找到生成的安装包: $builtSetup"
}

$finalSetup = Join-Path $ReleasesRoot "$setupBaseName.exe"
Copy-Item $builtSetup $finalSetup -Force

$latestSetup = Join-Path $ReleasesRoot "FanTuner_Setup_latest.exe"
Copy-Item $finalSetup $latestSetup -Force

$sizeMb = [math]::Round((Get-Item $finalSetup).Length / 1MB, 1)

Write-Host ""
Write-Host "==> 安装包构建完成" -ForegroundColor Green
Write-Host "    $finalSetup"
Write-Host "    大小: ${sizeMb} MB"
Write-Host "    快捷副本: $latestSetup"
Write-Host ""
Write-Host "双击 Setup.exe 即可选择安装目录并完成安装。" -ForegroundColor DarkGray
