<#
.SYNOPSIS
    Lookup NVIDIA driver settings from NVIDIA Profile Inspector's CustomSettingNames.xml

.DESCRIPTION
    Fetches the latest CustomSettingNames.xml from GitHub and allows searching for settings
    by name, ID, or value names. Displays values in both hex and decimal format.

.PARAMETER Search
    Search term - searches setting names, value names, and IDs

.PARAMETER Id
    Exact or partial setting ID to lookup (hex format, e.g., "0x00A879CF" or just "10835")

.PARAMETER Value
    Search specifically within value names (e.g., "Ultra" to find settings with Ultra option)

.PARAMETER Group
    Filter by group number (1-7) or name

.PARAMETER List
    Show compact list output (just names and IDs)

.PARAMETER Refresh
    Force re-download of the XML file from GitHub

.EXAMPLE
    .\npi-lookup.ps1 -Search "latency"

.EXAMPLE
    .\npi-lookup.ps1 -Value "ultra"

.EXAMPLE
    .\npi-lookup.ps1 -Id "10835"

.EXAMPLE
    .\npi-lookup.ps1 -Search "vsync" -List
#>

param(
    [string]$Search,
    [string]$Id,
    [string]$Value,
    [string]$Group,
    [switch]$List,
    [switch]$Refresh
)

$GitHubUrl = "https://raw.githubusercontent.com/Orbmu2k/nvidiaProfileInspector/master/nspector/CustomSettingNames.xml"
$CacheDir = Join-Path $PSScriptRoot ".cache"
$CachePath = Join-Path $CacheDir "CustomSettingNames.xml"

function Get-NpiXml {
    if (-not (Test-Path $CacheDir)) {
        New-Item -ItemType Directory -Path $CacheDir -Force | Out-Null
    }

    $needsDownload = $Refresh -or -not (Test-Path $CachePath)

    if (-not $needsDownload -and (Test-Path $CachePath)) {
        $age = (Get-Date) - (Get-Item $CachePath).LastWriteTime
        if ($age.TotalDays -gt 7) {
            $needsDownload = $true
        }
    }

    if ($needsDownload) {
        Write-Host "Downloading latest CustomSettingNames.xml from GitHub..." -ForegroundColor Cyan
        try {
            Invoke-WebRequest -Uri $GitHubUrl -OutFile $CachePath -UseBasicParsing
            Write-Host "Downloaded successfully.`n" -ForegroundColor Green
        }
        catch {
            Write-Host "Failed to download: $_" -ForegroundColor Red
            if (Test-Path $CachePath) {
                Write-Host "Using cached version.`n" -ForegroundColor Yellow
            }
            else {
                exit 1
            }
        }
    }

    return [xml](Get-Content $CachePath -Raw)
}

function Convert-HexToDecimal([string]$hex) {
    $hex = $hex -replace "^0x", ""
    return [Convert]::ToUInt32($hex, 16)
}

function Get-SettingValueNames($setting) {
    $names = @()
    if ($setting.SettingValues.CustomSettingValue) {
        foreach ($v in $setting.SettingValues.CustomSettingValue) {
            if ($v.UserfriendlyName) {
                $names += $v.UserfriendlyName
            }
        }
    }
    return $names
}

function Format-ListOutput($settings) {
    Write-Host ""
    Write-Host ("{0,-50} {1,-14} {2}" -f "Name", "ID", "Group") -ForegroundColor Cyan
    Write-Host ("-" * 80) -ForegroundColor DarkGray

    foreach ($s in $settings) {
        $name = $s.UserfriendlyName
        if ($name.Length -gt 48) { $name = $name.Substring(0, 45) + "..." }
        $grp = if ($s.GroupName) { $s.GroupName } else { "-" }
        Write-Host ("{0,-50} {1,-14} {2}" -f $name, $s.HexSettingID, $grp)
    }
    Write-Host ""
}

function Format-SettingOutput($setting, $highlightValue) {
    $name = $setting.UserfriendlyName
    $hexId = $setting.HexSettingID
    $decId = Convert-HexToDecimal $hexId

    Write-Host "`n$('=' * 70)" -ForegroundColor DarkGray
    Write-Host "  $name" -ForegroundColor White
    Write-Host "  ID: $hexId ($decId)" -ForegroundColor Gray
    if ($setting.GroupName) {
        Write-Host "  Group: $($setting.GroupName)" -ForegroundColor Gray
    }
    if ($setting.Description) {
        Write-Host "  Description: $($setting.Description)" -ForegroundColor DarkYellow
    }
    if ($setting.DriverMinVersion) {
        Write-Host "  Min Driver: $($setting.DriverMinVersion)" -ForegroundColor DarkGray
    }
    Write-Host "$('=' * 70)" -ForegroundColor DarkGray

    if ($setting.SettingValues.CustomSettingValue) {
        Write-Host "`n  Values:" -ForegroundColor Yellow
        Write-Host "  $('-' * 66)" -ForegroundColor DarkGray
        Write-Host ("  {0,-35} {1,-14} {2}" -f "Name", "Hex", "Decimal") -ForegroundColor Cyan
        Write-Host "  $('-' * 66)" -ForegroundColor DarkGray

        foreach ($value in $setting.SettingValues.CustomSettingValue) {
            $valueName = $value.UserfriendlyName
            $valueHex = $value.HexValue
            $valueDec = Convert-HexToDecimal $valueHex

            $origName = $valueName
            if ($valueName.Length -gt 33) {
                $valueName = $valueName.Substring(0, 30) + "..."
            }

            # Highlight matching values
            if ($highlightValue -and $origName -and $origName.ToLower().Contains($highlightValue.ToLower())) {
                Write-Host ("  {0,-35} {1,-14} {2}" -f $valueName, $valueHex, $valueDec) -ForegroundColor Green
            }
            else {
                Write-Host ("  {0,-35} {1,-14} {2}" -f $valueName, $valueHex, $valueDec)
            }
        }
    }

    Write-Host ""
}

# Main
if (-not $Search -and -not $Id -and -not $Value -and -not $Group) {
    Write-Host @"

NPI Setting Lookup Tool
=======================

Usage:
  -Search <term>    Search names, values, and IDs
  -Id <hex>         Lookup by ID (full or partial, e.g., "0x10835" or "10835")
  -Value <term>     Search specifically in value names (e.g., "Ultra")
  -Group <num>      Filter by group (1-7)
  -List             Compact output (just names and IDs)
  -Refresh          Force re-download from GitHub

Examples:
  .\npi-lookup.ps1 -Search "latency"           # Find latency settings
  .\npi-lookup.ps1 -Value "ultra"              # Find settings with "Ultra" option
  .\npi-lookup.ps1 -Id "10835"                 # Find settings with 10835 in ID
  .\npi-lookup.ps1 -Search "vsync" -List       # Compact list of vsync settings
  .\npi-lookup.ps1 -Group 2                    # All settings in group 2

"@ -ForegroundColor Cyan
    exit 0
}

$xml = Get-NpiXml
$settings = $xml.CustomSettingNames.Settings.CustomSetting

$results = @()
$valueHighlight = $null

if ($Id) {
    # Normalize and allow partial ID matching
    $normalizedId = $Id.ToUpper() -replace "^0X", ""
    $results = $settings | Where-Object {
        $settingId = $_.HexSettingID -replace "^0x", ""
        $settingId.ToUpper().Contains($normalizedId)
    }
}
elseif ($Value) {
    # Search specifically in value names
    $valueHighlight = $Value
    $searchLower = $Value.ToLower()
    $results = $settings | Where-Object {
        $valueNames = Get-SettingValueNames $_
        $found = $false
        foreach ($vn in $valueNames) {
            if ($vn.ToLower().Contains($searchLower)) {
                $found = $true
                break
            }
        }
        $found
    }
}
elseif ($Search) {
    # Search everywhere: names, IDs, and value names
    $searchLower = $Search.ToLower()
    $results = $settings | Where-Object {
        # Check setting name
        if ($_.UserfriendlyName -and $_.UserfriendlyName.ToLower().Contains($searchLower)) {
            return $true
        }
        # Check ID
        if ($_.HexSettingID -and $_.HexSettingID.ToLower().Contains($searchLower)) {
            return $true
        }
        # Check value names
        $valueNames = Get-SettingValueNames $_
        foreach ($vn in $valueNames) {
            if ($vn.ToLower().Contains($searchLower)) {
                return $true
            }
        }
        return $false
    }
}

# Apply group filter if specified
if ($Group -and $results) {
    $results = $results | Where-Object {
        if ($_.GroupName) {
            $_.GroupName.ToLower().Contains($Group.ToLower())
        }
        else {
            $false
        }
    }
}

if ($results.Count -eq 0) {
    Write-Host "`nNo settings found." -ForegroundColor Yellow
    exit 0
}

Write-Host "`nFound $($results.Count) setting(s):" -ForegroundColor Green

if ($List) {
    Format-ListOutput $results
}
else {
    foreach ($setting in $results) {
        Format-SettingOutput $setting $valueHighlight
    }
}
