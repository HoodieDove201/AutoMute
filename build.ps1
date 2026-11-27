param(
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"

$RootDir = $PSScriptRoot
$BuildDir = Join-Path $RootDir "build"
$DistDir = Join-Path $RootDir "dist"

New-Item -ItemType Directory -Force -Path $BuildDir | Out-Null
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "C# compiler not found at $Csc"
}

$FxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$IconPath = Join-Path $BuildDir "AutoMute.ico"

function New-AutoMuteIconFile([string]$OutPath) {
    Add-Type -AssemblyName System.Drawing
    $size = 32
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(16, 185, 129))
    $g.FillEllipse($bgBrush, 1, 1, 30, 30)

    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
    $speakerPts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(7, 13)),
        (New-Object System.Drawing.PointF(11.5, 13)),
        (New-Object System.Drawing.PointF(17, 8.5)),
        (New-Object System.Drawing.PointF(17, 23.5)),
        (New-Object System.Drawing.PointF(11.5, 19)),
        (New-Object System.Drawing.PointF(7, 19))
    )
    $g.FillPolygon($whiteBrush, $speakerPts)

    $wavePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 2.2)
    $wavePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $wavePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($wavePen, 16.0, 11.5, 6.0, 9.0, -55, 110)
    $g.DrawArc($wavePen, 18.0, 8.5, 8.5, 15.0, -55, 110)

    $wavePen.Dispose()
    $whiteBrush.Dispose()
    $bgBrush.Dispose()
    $g.Dispose()

    $dibDataSize = 40 + ($size * $size * 4) + ($size * 4)
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]1)

    $bw.Write([byte]$size)
    $bw.Write([byte]$size)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$dibDataSize)
    $bw.Write([uint32]22)

    $bw.Write([uint32]40)
    $bw.Write([int32]$size)
    $bw.Write([int32]($size * 2))
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]0)
    $bw.Write([uint32]($size * $size * 4))
    $bw.Write([int32]0)
    $bw.Write([int32]0)
    $bw.Write([uint32]0)
    $bw.Write([uint32]0)

    for ($y = $size - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $size; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $bw.Write([byte]$c.B)
            $bw.Write([byte]$c.G)
            $bw.Write([byte]$c.R)
            $bw.Write([byte]$c.A)
        }
    }

    $andMask = New-Object byte[] ($size * 4)
    $bw.Write($andMask)
    $bw.Flush()

    [System.IO.File]::WriteAllBytes($OutPath, $ms.ToArray())
    $bw.Dispose()
    $ms.Dispose()
    $bmp.Dispose()
}

Write-Host "Generating application icon..."
New-AutoMuteIconFile $IconPath

$AppSources = Get-ChildItem -Path (Join-Path $RootDir "src") -Filter "*.cs" -Recurse | ForEach-Object { $_.FullName }
$AppExe = Join-Path $BuildDir "AutoMute.exe"
$UninstallerExe = Join-Path $BuildDir "AutoMuteUninstaller.exe"
$SetupExe = Join-Path $DistDir "AutoMuteSetup.exe"
$TestExe = Join-Path $BuildDir "RuleEngineTests.exe"

Write-Host "Compiling build\AutoMute.exe..."
& $Csc /nologo /warn:4 /optimize+ /codepage:65001 /utf8output /target:winexe "/win32icon:$IconPath" `
    "/out:$AppExe" `
    "/r:$FxDir\System.dll" `
    "/r:$FxDir\System.Core.dll" `
    "/r:$FxDir\System.Drawing.dll" `
    "/r:$FxDir\System.Windows.Forms.dll" `
    "/r:$FxDir\System.Runtime.Serialization.dll" `
    "/r:$FxDir\System.Xml.dll" `
    $AppSources
if ($LASTEXITCODE -ne 0) { throw "Failed compiling AutoMute.exe" }

Write-Host "Compiling build\AutoMuteUninstaller.exe..."
& $Csc /nologo /warn:4 /optimize+ /codepage:65001 /utf8output /target:winexe "/win32icon:$IconPath" `
    "/out:$UninstallerExe" `
    "/r:$FxDir\System.dll" `
    "/r:$FxDir\System.Windows.Forms.dll" `
    (Join-Path $RootDir "installer\Uninstaller.cs")
if ($LASTEXITCODE -ne 0) { throw "Failed compiling AutoMuteUninstaller.exe" }

Write-Host "Packaging dist\AutoMuteSetup.exe..."
& $Csc /nologo /warn:4 /optimize+ /codepage:65001 /utf8output /target:winexe "/win32icon:$IconPath" `
    "/out:$SetupExe" `
    "/r:$FxDir\System.dll" `
    "/r:$FxDir\System.Drawing.dll" `
    "/r:$FxDir\System.Windows.Forms.dll" `
    "/resource:$AppExe,AutoMute.exe" `
    "/resource:$UninstallerExe,AutoMuteUninstaller.exe" `
    (Join-Path $RootDir "installer\SetupForm.cs")
if ($LASTEXITCODE -ne 0) { throw "Failed compiling AutoMuteSetup.exe" }

# Keep dist\ clean so only AutoMuteSetup.exe is distributed
foreach ($stale in @("AutoMute.exe", "AutoMuteUninstaller.exe")) {
    $stalePath = Join-Path $DistDir $stale
    if (Test-Path $stalePath) {
        Remove-Item $stalePath -Force
    }
}

if (-not $SkipTests) {
    Write-Host "Compiling RuleEngineTests.exe..."
    $CoreSources = Get-ChildItem -Path (Join-Path $RootDir "src\Core") -Filter "*.cs" | ForEach-Object { $_.FullName }
    & $Csc /nologo /warn:4 /optimize+ /codepage:65001 /utf8output /target:exe `
        "/out:$TestExe" `
        "/r:$FxDir\System.dll" `
        "/r:$FxDir\System.Core.dll" `
        "/r:$FxDir\System.Runtime.Serialization.dll" `
        "/r:$FxDir\System.Xml.dll" `
        $CoreSources `
        (Join-Path $RootDir "tests\RuleEngineTests.cs")
    if ($LASTEXITCODE -ne 0) { throw "Failed compiling RuleEngineTests.exe" }

    Write-Host "Running unit tests..."
    & $TestExe
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed with exit code $LASTEXITCODE" }
}

Write-Host ""
Write-Host "Build succeeded!"
Get-ChildItem $DistDir | Select-Object Name, Length, FullName | Format-Table -AutoSize
