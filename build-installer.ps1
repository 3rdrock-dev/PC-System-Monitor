param(
    [string]$Runtime = 'win-x64',
    [string]$PayloadPublishDir = 'artifacts\installer-payload',
    [string]$OutputDir = 'artifacts\installer'
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$appProject = Join-Path $repoRoot 'SystemMonitor\SystemMonitor.csproj'
$setupProject = Join-Path $repoRoot 'SystemMonitor.Setup\SystemMonitor.Setup.csproj'
$payloadProjectDir = Join-Path $repoRoot 'SystemMonitor.Setup\Payload'
$payloadZip = Join-Path $payloadProjectDir 'app.zip'
$payloadPublishPath = Join-Path $repoRoot $PayloadPublishDir
$outputPath = Join-Path $repoRoot $OutputDir

Remove-Item $payloadPublishPath -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue
Remove-Item $outputPath -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $payloadProjectDir | Out-Null
New-Item -ItemType Directory -Force -Path $payloadPublishPath | Out-Null
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null

Write-Host 'Publishing application payload...'
dotnet publish $appProject -c Release -r $Runtime --self-contained true -o $payloadPublishPath
if ($LASTEXITCODE -ne 0) {
    throw 'Application publish failed.'
}

Write-Host 'Compressing payload...'
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($payloadPublishPath, $payloadZip)

Write-Host 'Ensuring PawnIO sensor driver is bundled...'
$pawnIoInstaller = Join-Path $payloadProjectDir 'PawnIO_setup.exe'
$pawnIoUrl = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe'
$pawnIoSha256 = '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032'

$needsDownload = $true
if (Test-Path $pawnIoInstaller) {
    $existingHash = (Get-FileHash $pawnIoInstaller -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($existingHash -eq $pawnIoSha256) {
        $needsDownload = $false
    }
    else {
        Remove-Item $pawnIoInstaller -Force
    }
}

if ($needsDownload) {
    $previousProgress = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -Uri $pawnIoUrl -OutFile $pawnIoInstaller -UseBasicParsing
    }
    finally {
        $ProgressPreference = $previousProgress
    }
}

$actualHash = (Get-FileHash $pawnIoInstaller -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualHash -ne $pawnIoSha256) {
    throw "PawnIO installer hash mismatch. Expected $pawnIoSha256 but found $actualHash."
}

Write-Host 'Publishing setup application...'
dotnet publish $setupProject -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $outputPath
if ($LASTEXITCODE -ne 0) {
    throw 'Setup publish failed.'
}

$publishedSetup = Join-Path $outputPath 'Setup.exe'
if (-not (Test-Path $publishedSetup)) {
    throw "Expected setup executable not found at $publishedSetup."
}

$setupVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($publishedSetup).ProductVersion
if ([string]::IsNullOrWhiteSpace($setupVersion)) {
    $setupVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($publishedSetup).FileVersion
}

# Drop any build metadata (e.g. "1.2.1+abc123") so the file name stays clean.
$setupVersion = ($setupVersion -split '\+')[0]

$finalSetup = Join-Path $outputPath "Setup ver $setupVersion.exe"
Move-Item -Path $publishedSetup -Destination $finalSetup -Force

Write-Host "Setup output: $finalSetup"
