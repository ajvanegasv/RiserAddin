<#
.SYNOPSIS
    Builds and packages the RiserAddIn Windows installer (Revit 2023-2027 plugin + MCP server).

.DESCRIPTION
    Runs unit tests, builds RiserAddIn for Autodesk Revit 2023-2027, publishes
    RiserAddIn.McpServer for win-x64, and compiles installer/RiserAddIn.iss using Inno Setup 6.
    Compatible with Windows PowerShell 5.1+ and PowerShell 7+.
#>
[CmdletBinding()]
param(
    [string]$Version = '1.0.0',

    [ValidateSet('2023', '2024', '2025', '2026', '2027')]
    [string[]]$RevitVersions = @('2023', '2024', '2025', '2026', '2027'),

    [switch]$SkipTests,

    [switch]$SkipInnoSetup,

    [switch]$FrameworkDependentMcp
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$allRevitVersions = @('2023', '2024', '2025', '2026', '2027')
$revitConfigMap = @{
    '2023' = 'Release.R23'
    '2024' = 'Release.R24'
    '2025' = 'Release.R25'
    '2026' = 'Release.R26'
    '2027' = 'Release.R27'
}

if ($Version -notmatch '^\d+\.\d+\.\d+(\.\d+)?\z') {
    throw "Invalid -Version '$Version'. Expected semantic/file version format like '1.0.0' or '1.0.0.0'."
}

if (-not $SkipInnoSetup) {
    $missingVersions = @()
    foreach ($requiredYear in $allRevitVersions) {
        if ($RevitVersions -notcontains $requiredYear) {
            $missingVersions += $requiredYear
        }
    }

    if ($missingVersions.Count -gt 0) {
        throw ("RiserAddIn.iss requires staging folders for all Revit versions (2023-2027). Missing: {0}. " +
               "Include all 5 versions or pass -SkipInnoSetup for partial staging builds.") -f ($missingVersions -join ', ')
    }
}

$installerDir = $PSScriptRoot
$repoRoot = Split-Path -Path $installerDir -Parent
$stagingDir = Join-Path $installerDir 'staging'
$outputDir = Join-Path $installerDir 'output'
$revitCsproj = Join-Path $repoRoot 'RiserAddIn\RiserAddIn.csproj'
$mcpCsproj = Join-Path $repoRoot 'RiserAddIn.McpServer\RiserAddIn.McpServer.csproj'
$testsCsproj = Join-Path $repoRoot 'tests\RiserAddIn.Tests\RiserAddIn.Tests.csproj'
$issPath = Join-Path $installerDir 'RiserAddIn.iss'

function Write-Step {
    param([string]$Message)
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Find-IsccExecutable {
    $cmd = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $cmd -and -not [string]::IsNullOrWhiteSpace($cmd.Source)) {
        return $cmd.Source
    }

    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates += Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates += Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'
    }
    if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
        $candidates += Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
    }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return $candidate
        }
    }

    return $null
}

Write-Step "Cleaning staging and output directories"
if (Test-Path -LiteralPath $stagingDir) {
    Remove-Item -LiteralPath $stagingDir -Recurse -Force
}
if (Test-Path -LiteralPath $outputDir) {
    Remove-Item -LiteralPath $outputDir -Recurse -Force
}
[System.IO.Directory]::CreateDirectory($stagingDir) | Out-Null
[System.IO.Directory]::CreateDirectory($outputDir) | Out-Null

if (-not $SkipTests) {
    Write-Step "Running unit tests"
    & dotnet test $testsCsproj -c Release
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet test failed with exit code $LASTEXITCODE."
    }
}
else {
    Write-Host "Skipping unit tests (-SkipTests)." -ForegroundColor Yellow
}

foreach ($year in $RevitVersions) {
    $configuration = $revitConfigMap[$year]
    $yearStagingDir = Join-Path $stagingDir ("revit\$year")
    [System.IO.Directory]::CreateDirectory($yearStagingDir) | Out-Null

    $revitConfigBinDir = Join-Path $repoRoot ("RiserAddIn\bin\$configuration")
    if (Test-Path -LiteralPath $revitConfigBinDir) {
        Remove-Item -LiteralPath $revitConfigBinDir -Recurse -Force
    }

    Write-Step "Building & staging RiserAddIn for Revit $year ($configuration)"
    & dotnet build $revitCsproj `
        -c $configuration `
        -p:DeployAddin=false `
        -p:PublishAddin=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        "-p:AddinPublishDir=$yearStagingDir" `
        "-p:Version=$Version"

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed for Revit $year ($configuration) with exit code $LASTEXITCODE."
    }

    $addinFile = Join-Path $yearStagingDir 'RiserAddIn.addin'
    $dllFile = Join-Path $yearStagingDir 'RiserAddIn\RiserAddIn.dll'

    if (-not (Test-Path -LiteralPath $addinFile)) {
        throw "Expected staged manifest not found for Revit ${year}: $addinFile"
    }
    if (-not (Test-Path -LiteralPath $dllFile)) {
        throw "Expected staged assembly not found for Revit ${year}: $dllFile"
    }
}

$mcpStagingDir = Join-Path $stagingDir 'mcp'
[System.IO.Directory]::CreateDirectory($mcpStagingDir) | Out-Null

if ($FrameworkDependentMcp) {
    Write-Step "Publishing RiserAddIn.McpServer (win-x64, framework-dependent)"
    & dotnet publish $mcpCsproj `
        -c Release `
        -r win-x64 `
        --self-contained false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        "-p:Version=$Version" `
        -o $mcpStagingDir
}
else {
    Write-Step "Publishing RiserAddIn.McpServer (win-x64, self-contained single-file)"
    & dotnet publish $mcpCsproj `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        "-p:Version=$Version" `
        -o $mcpStagingDir
}

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed for RiserAddIn.McpServer with exit code $LASTEXITCODE."
}

$mcpExePath = Join-Path $mcpStagingDir 'RiserAddIn.McpServer.exe'
if (-not (Test-Path -LiteralPath $mcpExePath)) {
    throw "Expected published MCP executable not found: $mcpExePath"
}

if ($SkipInnoSetup) {
    Write-Step "Staging complete (-SkipInnoSetup specified)"
    Write-Host "Staging directory: $stagingDir" -ForegroundColor Green
    exit 0
}

Write-Step "Locating Inno Setup 6 compiler (ISCC.exe)"
$isccPath = Find-IsccExecutable
if ([string]::IsNullOrWhiteSpace($isccPath)) {
    throw "Inno Setup 6 compiler (ISCC.exe) was not found. Install it via: winget install JRSoftware.InnoSetup"
}
Write-Host "Using ISCC.exe: $isccPath"

Write-Step "Compiling installer with Inno Setup 6 (Version $Version)"
& $isccPath "/DMyAppVersion=$Version" "/DStagingDir=$stagingDir" "/DOutputDir=$outputDir" $issPath
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE."
}

$installerExePath = Join-Path $outputDir "RiserAddIn-Setup-$Version.exe"
if (-not (Test-Path -LiteralPath $installerExePath)) {
    throw "Expected installer executable was not produced: $installerExePath"
}

$installerFile = Get-Item -LiteralPath $installerExePath
$sizeMb = [Math]::Round($installerFile.Length / 1MB, 2)

Write-Host ""
Write-Host "Installer built successfully!" -ForegroundColor Green
Write-Host "  File: $installerExePath"
Write-Host "  Size: $sizeMb MB"
