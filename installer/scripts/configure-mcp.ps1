<#
.SYNOPSIS
    Configures or removes the RiserAddIn MCP server entry in Antigravity's mcp_config.json.

.DESCRIPTION
    Safely merges or removes a single server entry inside "mcpServers" while preserving
    all other MCP servers and top-level JSON properties. Compatible with Windows PowerShell 5.1
    and PowerShell 7+. Writes UTF-8 without BOM and creates backups before modifying files.
#>
[CmdletBinding()]
param(
    [ValidateSet('Install', 'Remove')]
    [string]$Action = 'Install',

    [string]$ServerName = 'riser-mep',

    [string]$ExecutablePath = '',

    [string[]]$ConfigPaths = @(),

    [string]$LogPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Prevent Windows PowerShell 5.1 from serializing arrays as {"value": [...], "Count": N}.
Remove-TypeData -TypeName System.Array -ErrorAction Ignore

if ([string]::IsNullOrWhiteSpace($LogPath) -and -not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
    $LogPath = Join-Path $env:LOCALAPPDATA 'RiserAddIn\mcp-config.log'
}

function Write-Log {
    param(
        [string]$Level,
        [string]$Message
    )

    if ([string]::IsNullOrWhiteSpace($LogPath)) {
        return
    }

    try {
        $logDir = Split-Path -Path $LogPath -Parent
        if (-not [string]::IsNullOrWhiteSpace($logDir) -and -not (Test-Path -LiteralPath $logDir)) {
            [System.IO.Directory]::CreateDirectory($logDir) | Out-Null
        }

        $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
        $line = "[$timestamp] [$Level] $Message" + [Environment]::NewLine
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        [System.IO.File]::AppendAllText($LogPath, $line, $utf8NoBom)
    }
    catch {
        # Never crash the installer/uninstaller if logging fails.
    }
}

function ConvertTo-OrderedMap {
    param(
        [AllowNull()]
        $Value
    )

    if ($null -eq $Value) {
        return $null
    }

    if ($Value -is [System.Management.Automation.PSCustomObject]) {
        $map = [ordered]@{}
        foreach ($prop in $Value.PSObject.Properties) {
            $convertedProp = ConvertTo-OrderedMap -Value $prop.Value
            if ($null -ne $convertedProp -and ($convertedProp -is [System.Management.Automation.PSObject]) -and ($convertedProp.PSObject.BaseObject -is [System.Array])) {
                $convertedProp = $convertedProp.PSObject.BaseObject
            }
            $map[$prop.Name] = $convertedProp
        }
        return $map
    }

    if ($Value -is [System.Collections.IDictionary]) {
        $map = [ordered]@{}
        foreach ($key in $Value.Keys) {
            $convertedVal = ConvertTo-OrderedMap -Value $Value[$key]
            if ($null -ne $convertedVal -and ($convertedVal -is [System.Management.Automation.PSObject]) -and ($convertedVal.PSObject.BaseObject -is [System.Array])) {
                $convertedVal = $convertedVal.PSObject.BaseObject
            }
            $map[$key] = $convertedVal
        }
        return $map
    }

    if (($Value -is [System.Collections.IEnumerable]) -and -not ($Value -is [string])) {
        $list = New-Object System.Collections.ArrayList
        foreach ($item in $Value) {
            $converted = ConvertTo-OrderedMap -Value $item
            if ($null -ne $converted -and ($converted -is [System.Management.Automation.PSObject]) -and ($converted.PSObject.BaseObject -is [System.Array])) {
                $converted = $converted.PSObject.BaseObject
            }
            [void]$list.Add($converted)
        }
        [object[]]$array = $list.ToArray()
        return , $array
    }

    return $Value
}

function Resolve-TargetConfigPaths {
    param(
        [string]$Mode,
        [string[]]$ExplicitPaths
    )

    $resolved = New-Object System.Collections.ArrayList
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

    if ($null -ne $ExplicitPaths -and $ExplicitPaths.Count -gt 0) {
        foreach ($path in $ExplicitPaths) {
            if ([string]::IsNullOrWhiteSpace($path)) {
                continue
            }
            $trimmed = $path.Trim()
            if ($seen.Add($trimmed)) {
                [void]$resolved.Add($trimmed)
            }
        }
        return , $resolved.ToArray()
    }

    $userProfile = $env:USERPROFILE
    if ([string]::IsNullOrWhiteSpace($userProfile)) {
        $userProfile = [Environment]::GetFolderPath('UserProfile')
    }

    if ([string]::IsNullOrWhiteSpace($userProfile)) {
        throw 'Unable to determine user profile directory for default Antigravity MCP config paths.'
    }

    $primaryPath = Join-Path $userProfile '.gemini\config\mcp_config.json'
    $legacyPath = Join-Path $userProfile '.gemini\antigravity\mcp_config.json'

    if ($Mode -eq 'Install') {
        if ($seen.Add($primaryPath)) {
            [void]$resolved.Add($primaryPath)
        }
        if ((Test-Path -LiteralPath $legacyPath -PathType Leaf) -and $seen.Add($legacyPath)) {
            [void]$resolved.Add($legacyPath)
        }
    }
    else {
        if ((Test-Path -LiteralPath $primaryPath -PathType Leaf) -and $seen.Add($primaryPath)) {
            [void]$resolved.Add($primaryPath)
        }
        if ((Test-Path -LiteralPath $legacyPath -PathType Leaf) -and $seen.Add($legacyPath)) {
            [void]$resolved.Add($legacyPath)
        }
    }

    return , $resolved.ToArray()
}

function Backup-InvalidConfig {
    param(
        [string]$ConfigPath,
        [string]$Reason
    )

    $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $invalidBackupPath = "$ConfigPath.invalid.$timestamp.bak"
    try {
        [System.IO.File]::Copy($ConfigPath, $invalidBackupPath, $true)
        Write-Log -Level 'WARN' -Message "Skipped '$ConfigPath' ($Reason). Original file preserved and backed up to '$invalidBackupPath'."
    }
    catch {
        Write-Log -Level 'WARN' -Message "Skipped '$ConfigPath' ($Reason). Failed to create invalid backup: $($_.Exception.Message)"
    }
}

function Write-JsonUtf8NoBom {
    param(
        [string]$ConfigPath,
        [System.Collections.IDictionary]$RootObject
    )

    $parentDir = Split-Path -Path $ConfigPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($parentDir) -and -not (Test-Path -LiteralPath $parentDir)) {
        [System.IO.Directory]::CreateDirectory($parentDir) | Out-Null
    }

    $json = ConvertTo-Json -InputObject $RootObject -Depth 10
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($ConfigPath, $json + [Environment]::NewLine, $utf8NoBom)
}

function Update-McpConfigFile {
    param(
        [string]$ConfigPath,
        [string]$Mode,
        [string]$Name,
        [string]$ExePath
    )

    $fileExists = Test-Path -LiteralPath $ConfigPath -PathType Leaf

    if ($Mode -eq 'Remove' -and -not $fileExists) {
        Write-Log -Level 'INFO' -Message "Config file not found for removal, skipping: '$ConfigPath'."
        return
    }

    $root = $null
    $hasExistingContent = $false

    if ($fileExists) {
        $rawContent = [System.IO.File]::ReadAllText($ConfigPath, [System.Text.Encoding]::UTF8)
        if ([string]::IsNullOrWhiteSpace($rawContent)) {
            if ($Mode -eq 'Remove') {
                Write-Log -Level 'INFO' -Message "Config file is empty, nothing to remove: '$ConfigPath'."
                return
            }
            Write-Log -Level 'INFO' -Message "Existing config file is empty; initializing new structure: '$ConfigPath'."
            $root = [ordered]@{
                mcpServers = [ordered]@{}
            }
        }
        else {
            $hasExistingContent = $true
            if (-not $rawContent.TrimStart().StartsWith('{')) {
                Backup-InvalidConfig -ConfigPath $ConfigPath -Reason 'Root JSON value is not an object'
                return
            }

            try {
                $parsed = ConvertFrom-Json -InputObject $rawContent
            }
            catch {
                Backup-InvalidConfig -ConfigPath $ConfigPath -Reason "Invalid JSON: $($_.Exception.Message)"
                return
            }

            if ($null -eq $parsed -or (-not ($parsed -is [System.Management.Automation.PSCustomObject]) -and -not ($parsed -is [System.Collections.IDictionary]))) {
                Backup-InvalidConfig -ConfigPath $ConfigPath -Reason 'Root JSON value is not an object'
                return
            }

            $root = ConvertTo-OrderedMap -Value $parsed
        }
    }
    else {
        $root = [ordered]@{
            mcpServers = [ordered]@{}
        }
    }

    if ($Mode -eq 'Install') {
        if (-not $root.Contains('mcpServers') -or $null -eq $root['mcpServers']) {
            $root['mcpServers'] = [ordered]@{}
        }
        elseif (-not ($root['mcpServers'] -is [System.Collections.IDictionary])) {
            Backup-InvalidConfig -ConfigPath $ConfigPath -Reason '"mcpServers" property is not a JSON object'
            return
        }

        if ($fileExists -and $hasExistingContent) {
            $backupPath = "$ConfigPath.bak"
            [System.IO.File]::Copy($ConfigPath, $backupPath, $true)
            Write-Log -Level 'INFO' -Message "Created backup '$backupPath'."
        }

        $root['mcpServers'][$Name] = [ordered]@{
            command = $ExePath
            args    = [object[]]@()
        }

        Write-JsonUtf8NoBom -ConfigPath $ConfigPath -RootObject $root
        Write-Log -Level 'INFO' -Message "Configured MCP server '$Name' -> '$ExePath' in '$ConfigPath'."
    }
    else {
        if (-not $root.Contains('mcpServers') -or $null -eq $root['mcpServers'] -or -not ($root['mcpServers'] -is [System.Collections.IDictionary])) {
            Write-Log -Level 'INFO' -Message "No 'mcpServers' object found in '$ConfigPath'; nothing to remove."
            return
        }

        if (-not $root['mcpServers'].Contains($Name)) {
            Write-Log -Level 'INFO' -Message "MCP server '$Name' not found in '$ConfigPath'; leaving file unchanged."
            return
        }

        $backupPath = "$ConfigPath.bak"
        [System.IO.File]::Copy($ConfigPath, $backupPath, $true)
        Write-Log -Level 'INFO' -Message "Created backup '$backupPath'."

        $root['mcpServers'].Remove($Name)
        Write-JsonUtf8NoBom -ConfigPath $ConfigPath -RootObject $root
        Write-Log -Level 'INFO' -Message "Removed MCP server '$Name' from '$ConfigPath'."
    }
}

try {
    Write-Log -Level 'INFO' -Message "Starting configure-mcp.ps1 (Action=$Action, ServerName=$ServerName)."

    if ([string]::IsNullOrWhiteSpace($ServerName)) {
        throw 'Parameter -ServerName must not be empty.'
    }

    if ($Action -eq 'Install' -and [string]::IsNullOrWhiteSpace($ExecutablePath)) {
        throw 'Parameter -ExecutablePath is required when -Action is Install.'
    }

    $targets = Resolve-TargetConfigPaths -Mode $Action -ExplicitPaths $ConfigPaths

    if ($null -eq $targets -or @($targets).Count -eq 0) {
        Write-Log -Level 'INFO' -Message "No target MCP configuration files to process for Action=$Action."
        exit 0
    }

    foreach ($targetPath in $targets) {
        Update-McpConfigFile -ConfigPath $targetPath -Mode $Action -Name $ServerName -ExePath $ExecutablePath
    }

    Write-Log -Level 'INFO' -Message "Finished configure-mcp.ps1 (Action=$Action)."
    exit 0
}
catch {
    Write-Log -Level 'ERROR' -Message "Unhandled error: $($_.Exception.Message)"
    Write-Error $_.Exception.Message
    exit 1
}
