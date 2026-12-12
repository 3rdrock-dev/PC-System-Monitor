param(
    [ValidateSet('None', 'Major', 'Minor', 'Patch')]
    [string]$Bump = 'None',
    [string]$Runtime = 'win-x64',
    [string]$PayloadPublishDir = 'artifacts\installer-payload',
    [string]$OutputDir = 'artifacts\installer'
)

$ErrorActionPreference = 'Stop'

function Read-PromptValue {
    param(
        [string]$Prompt,
        [string]$DefaultValue,
        [string[]]$ValidValues
    )

    while ($true) {
        $suffix = if ($ValidValues) { " ($($ValidValues -join '/'))" } else { '' }
        $response = Read-Host "$Prompt$suffix [$DefaultValue]"

        if ([string]::IsNullOrWhiteSpace($response)) {
            return $DefaultValue
        }

        if ($ValidValues -and ($ValidValues -notcontains $response)) {
            Write-Host "Please enter one of: $($ValidValues -join ', ')" -ForegroundColor Yellow
            continue
        }

        return $response
    }
}

# Any parameter not supplied explicitly on the command line is prompted for
# interactively, so the script can be launched bare (e.g. "./build-installer.ps1")
# and still ask for all four options. Passing parameters explicitly (useful for
# automation/CI) skips the matching prompt.
if (-not $PSBoundParameters.ContainsKey('Bump')) {
    $Bump = Read-PromptValue -Prompt 'Version bump' -DefaultValue $Bump -ValidValues @('None', 'Major', 'Minor', 'Patch')
}

if (-not $PSBoundParameters.ContainsKey('Runtime')) {
    $Runtime = Read-PromptValue -Prompt 'Target runtime' -DefaultValue $Runtime
}

if (-not $PSBoundParameters.ContainsKey('PayloadPublishDir')) {
    $PayloadPublishDir = Read-PromptValue -Prompt 'Payload publish directory' -DefaultValue $PayloadPublishDir
}

if (-not $PSBoundParameters.ContainsKey('OutputDir')) {
    $OutputDir = Read-PromptValue -Prompt 'Installer output directory' -DefaultValue $OutputDir
}

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$appProject = Join-Path $repoRoot 'SystemMonitor\SystemMonitor.csproj'
$setupProject = Join-Path $repoRoot 'SystemMonitor.Setup\SystemMonitor.Setup.csproj'
$payloadProjectDir = Join-Path $repoRoot 'SystemMonitor.Setup\Payload'
$payloadZip = Join-Path $payloadProjectDir 'app.zip'
$payloadPublishPath = Join-Path $repoRoot $PayloadPublishDir
$outputPath = Join-Path $repoRoot $OutputDir
$buildPropsPath = Join-Path $repoRoot 'Directory.Build.props'

if ($Bump -ne 'None') {
    $propsBytes = [System.IO.File]::ReadAllBytes($buildPropsPath)
    $hasBom = $propsBytes.Length -ge 3 -and $propsBytes[0] -eq 0xEF -and $propsBytes[1] -eq 0xBB -and $propsBytes[2] -eq 0xBF
    $propsText = [System.IO.File]::ReadAllText($buildPropsPath)

    $versionMatch = [regex]::Match($propsText, '<AppVersion>(\d+)\.(\d+)\.(\d+)</AppVersion>')
    if (-not $versionMatch.Success) {
        throw "Could not find a major.minor.patch <AppVersion> in $buildPropsPath."
    }

    $major = [int]$versionMatch.Groups[1].Value
    $minor = [int]$versionMatch.Groups[2].Value
    $patch = [int]$versionMatch.Groups[3].Value
    $oldVersion = "$major.$minor.$patch"

    switch ($Bump) {
        'Major' { $major++; $minor = 0; $patch = 0 }
        'Minor' { $minor++; $patch = 0 }
        'Patch' { $patch++ }
    }

    $newVersion = "$major.$minor.$patch"
    $propsText = $propsText.Remove($versionMatch.Index, $versionMatch.Length).Insert($versionMatch.Index, "<AppVersion>$newVersion</AppVersion>")
    [System.IO.File]::WriteAllText($buildPropsPath, $propsText, (New-Object System.Text.UTF8Encoding($hasBom)))

    Write-Host "Version bumped ($Bump): $oldVersion -> $newVersion"
}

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
# IncludeAllContentForSelfExtract is required: WPF's DirectWriteForwarder.dll is a
# mixed-mode assembly that cannot be loaded from inside a single-file bundle, so
# everything is extracted to a temp folder at startup instead.
dotnet publish $setupProject -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=none -o $outputPath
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
