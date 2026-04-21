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
Compress-Archive -Path (Join-Path $payloadPublishPath '*') -DestinationPath $payloadZip -Force

Write-Host 'Publishing setup application...'
dotnet publish $setupProject -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -o $outputPath
if ($LASTEXITCODE -ne 0) {
    throw 'Setup publish failed.'
}

Write-Host "Setup output: $outputPath"
