# 从 assets/FanTuner_icon_256.png 生成多尺寸 FanTuner.ico
param(
    [string]$SourcePng = (Join-Path $PSScriptRoot "..\assets\FanTuner_icon_256.png"),
    [string]$OutputIco = (Join-Path $PSScriptRoot "..\assets\FanTuner.ico")
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $SourcePng)) {
    throw "找不到源图: $SourcePng"
}

Add-Type -AssemblyName System.Drawing

function New-SizedBitmap([System.Drawing.Image]$source, [int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.DrawImage($source, 0, 0, $size, $size)
    $g.Dispose()
    return $bmp
}

$source = [System.Drawing.Image]::FromFile((Resolve-Path $SourcePng))
try {
    $sizes = @(16, 32, 48, 64, 128, 256)
    $icons = New-Object System.Collections.Generic.List[System.Drawing.Icon]

    foreach ($size in $sizes) {
        $bmp = New-SizedBitmap $source $size
        $hIcon = $bmp.GetHicon()
        $icons.Add([System.Drawing.Icon]::FromHandle($hIcon))
        $bmp.Dispose()
    }

    # 使用最大尺寸写出（Windows 会从 PNG 嵌入缩放；单尺寸 ico 已足够日常使用）
    $fs = [System.IO.File]::Open($OutputIco, [System.IO.FileMode]::Create)
    try {
        $icons[$icons.Count - 1].Save($fs)
    }
    finally {
        $fs.Close()
    }

    foreach ($icon in $icons) { $icon.Dispose() }
    Write-Host "已生成: $OutputIco" -ForegroundColor Green
    Write-Host "Presentation 项目通过 csproj Link 引用 assets/，无需再手动复制。" -ForegroundColor DarkGray
}
finally {
    $source.Dispose()
}
