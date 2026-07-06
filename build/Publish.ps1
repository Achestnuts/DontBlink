param(
    [string]$Version = "0.1.1",
    [string]$Configuration = "Release",
    [string]$NsisPath = "E:\WORK_software\lang\some_tools\NSIS\makensis.exe",
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$artifactsRoot = Join-Path $root "artifacts"
$releaseRoot = Join-Path $artifactsRoot "release\$Version"
$stagingRoot = Join-Path $artifactsRoot ".staging\$Version"
$publishRoot = Join-Path $stagingRoot "publish"
$portableRoot = Join-Path $stagingRoot "DontBlink-$Version-win-x64"

function Assert-UnderArtifacts([string]$Path) {
    $full = [System.IO.Path]::GetFullPath($Path)
    $allowed = [System.IO.Path]::GetFullPath($artifactsRoot) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $full.StartsWith($allowed, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "拒绝操作 artifacts 之外的路径：$full"
    }
}

foreach ($path in @($releaseRoot, $stagingRoot)) {
    Assert-UnderArtifacts $path
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}

New-Item -ItemType Directory -Path $releaseRoot, $publishRoot, $portableRoot -Force | Out-Null

& dotnet publish (Join-Path $root "src\DontBlink.App\DontBlink.App.csproj") `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    --output $publishRoot `
    /p:Version=$Version `
    /p:PublishSingleFile=true `
    /p:IncludeNativeLibrariesForSelfExtract=true `
    /p:DebugType=None `
    /p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败，退出码 $LASTEXITCODE" }

$appPath = Join-Path $publishRoot "DontBlink.App.exe"
if (-not (Test-Path -LiteralPath $appPath)) {
    throw "未找到单文件发布结果：$appPath"
}

Copy-Item -LiteralPath $appPath -Destination $portableRoot
Copy-Item -LiteralPath (Join-Path $root "LICENSE") -Destination $portableRoot
Copy-Item -LiteralPath (Join-Path $root "NOTICE") -Destination $portableRoot
Copy-Item -LiteralPath (Join-Path $root "README.md") -Destination $portableRoot
Copy-Item -LiteralPath (Join-Path $root "docs\release\$Version.md") -Destination (Join-Path $portableRoot "RELEASE-NOTES.md")

$zipPath = Join-Path $releaseRoot "DontBlink-$Version-win-x64-portable.zip"
Compress-Archive -Path (Join-Path $portableRoot "*") -DestinationPath $zipPath -CompressionLevel Optimal

if (-not $SkipInstaller) {
    if (-not (Test-Path -LiteralPath $NsisPath)) {
        throw "未找到 NSIS 编译器：$NsisPath"
    }

    & $NsisPath `
        "/INPUTCHARSET" "UTF8" `
        "/DVERSION=$Version" `
        "/DSOURCE_DIR=$portableRoot" `
        "/DOUTPUT_DIR=$releaseRoot" `
        (Join-Path $root "installer\DontBlink.nsi")
    if ($LASTEXITCODE -ne 0) { throw "NSIS 编译失败，退出码 $LASTEXITCODE" }
}

$releaseNotes = Join-Path $root "docs\release\$Version.md"
Copy-Item -LiteralPath $releaseNotes -Destination (Join-Path $releaseRoot "RELEASE-NOTES.md")

$hashFiles = Get-ChildItem -LiteralPath $releaseRoot -File |
    Where-Object { $_.Extension -in ".zip", ".exe" } |
    Sort-Object Name
$hashLines = foreach ($file in $hashFiles) {
    $hash = Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256
    "$($hash.Hash.ToLowerInvariant())  $($file.Name)"
}
[System.IO.File]::WriteAllLines((Join-Path $releaseRoot "SHA256SUMS.txt"), $hashLines)

Write-Host "发布完成：$releaseRoot"
