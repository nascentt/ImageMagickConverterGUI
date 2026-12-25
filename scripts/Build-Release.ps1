[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z0-9._-]+$')]
    [string]$Version,

    [string]$OutputDirectory = "$(Split-Path -Parent $PSScriptRoot)/artifacts"
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$upstreamPath = Join-Path $repoRoot 'ImageMagick/UPSTREAM.txt'
$upstream = Get-Content -LiteralPath $upstreamPath -Raw

$archiveUrlMatch = [regex]::Match($upstream, '(?m)^Archive:\s*(\S+)\s*$')
$hashMatch = [regex]::Match($upstream, '(?m)^Archive SHA-256:\s*([A-Fa-f0-9]{64})\s*$')
if (-not $archiveUrlMatch.Success -or -not $hashMatch.Success) {
    throw "Could not read the pinned archive URL and SHA-256 from $upstreamPath"
}
$archiveUrl = $archiveUrlMatch.Groups[1].Value
$expectedHash = $hashMatch.Groups[1].Value.ToUpperInvariant()

$sevenZipCommand = Get-Command '7z.exe' -ErrorAction SilentlyContinue
if ($null -eq $sevenZipCommand) { $sevenZipCommand = Get-Command '7z' -ErrorAction SilentlyContinue }
$sevenZipPath = if ($null -ne $sevenZipCommand) { $sevenZipCommand.Source } else { $null }
if ([string]::IsNullOrWhiteSpace($sevenZipPath)) {
    $knownPath = Join-Path $env:ProgramFiles '7-Zip/7z.exe'
    if (Test-Path -LiteralPath $knownPath -PathType Leaf) { $sevenZipPath = $knownPath }
}
if ([string]::IsNullOrWhiteSpace($sevenZipPath)) { throw '7-Zip is required to unpack the official ImageMagick portable archive.' }

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
$zipName = "ImageMagick-Converter-GUI-$Version-win-x64.zip"
$zipPath = Join-Path $OutputDirectory $zipName
if (Test-Path -LiteralPath $zipPath) { throw "Refusing to overwrite existing release package: $zipPath" }

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("ImageMagickConverterGUI-" + [guid]::NewGuid().ToString('N'))
$archivePath = Join-Path $tempRoot 'ImageMagick.7z'
$extractPath = Join-Path $tempRoot 'upstream'
$publishPath = Join-Path $tempRoot 'publish'
$bundlePath = Join-Path $publishPath 'ImageMagick'

try {
    New-Item -ItemType Directory -Force -Path $tempRoot, $extractPath | Out-Null
    Write-Host "Downloading pinned ImageMagick archive..."
    Invoke-WebRequest -Uri $archiveUrl -OutFile $archivePath

    $actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actualHash -ne $expectedHash) { throw "ImageMagick SHA-256 mismatch. Expected $expectedHash; got $actualHash." }

    Write-Host "Extracting ImageMagick archive..."
    & $sevenZipPath x $archivePath "-o$extractPath" -y | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "7-Zip extraction failed with exit code $LASTEXITCODE." }

    Write-Host "Publishing the Windows x64 GUI..."
    $projectPath = Join-Path $repoRoot 'ImageMagickGui.csproj'
    & dotnet publish $projectPath -c Release -p:SelfContained=false -o $publishPath --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

    $magickFile = Get-ChildItem -LiteralPath $extractPath -Filter 'magick.exe' -File -Recurse | Select-Object -First 1
    if ($null -eq $magickFile) { throw 'The downloaded archive did not contain magick.exe.' }
    $runtimeFiles = @(
        'magick.exe', 'LICENSE.txt', 'NOTICE.txt', 'colors.xml', 'configure.xml',
        'delegates.xml', 'english.xml', 'locale.xml', 'log.xml', 'mime.xml',
        'policy.xml', 'sRGB.icc', 'thresholds.xml', 'type-ghostscript.xml', 'type.xml'
    )
    New-Item -ItemType Directory -Force -Path $bundlePath | Out-Null
    foreach ($file in $runtimeFiles) {
        $sourcePath = Join-Path $magickFile.DirectoryName $file
        if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) { throw "Required ImageMagick runtime file is missing: $sourcePath" }
        Copy-Item -LiteralPath $sourcePath -Destination $bundlePath
    }

    $upstreamDestination = Join-Path $bundlePath 'UPSTREAM.txt'
    if (-not (Test-Path -LiteralPath $upstreamDestination)) { Copy-Item -LiteralPath $upstreamPath -Destination $upstreamDestination }
    Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') -Destination $publishPath
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $publishPath
    $docsImageDestination = Join-Path $publishPath 'docs/images'
    New-Item -ItemType Directory -Force -Path $docsImageDestination | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/images/app-screenshot.png') -Destination $docsImageDestination

    $env:MAGICK_CONFIGURE_PATH = $bundlePath
    $bundledMagick = Join-Path $bundlePath 'magick.exe'
    & $bundledMagick -version | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'The bundled ImageMagick executable failed its version check.' }
    $smokeOutput = Join-Path $tempRoot 'release-smoke.webp'
    & $bundledMagick -size 16x16 xc:magenta $smokeOutput
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $smokeOutput -PathType Leaf) -or (Get-Item $smokeOutput).Length -eq 0) {
        throw 'The bundled ImageMagick WebP smoke test failed.'
    }

    Write-Host "Creating release archive $zipPath"
    Compress-Archive -Path (Join-Path $publishPath '*') -DestinationPath $zipPath -CompressionLevel Optimal
    Write-Host "Release package ready: $zipPath"
}
finally {
    if (Test-Path -LiteralPath $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force }
}
