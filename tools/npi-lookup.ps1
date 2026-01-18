<#
.SYNOPSIS
    Lookup NVIDIA driver settings from NVIDIA Profile Inspector's CustomSettingNames.xml

.DESCRIPTION
    Fetches the latest CustomSettingNames.xml from GitHub and allows searching for settings
    by name or hex ID. Displays values in both hex and decimal format for use in CuratedSettings.json.

.PARAMETER Search
    Search term to find settings (searches name and ID)

.PARAMETER Id
    Exact setting ID to lookup (hex format, e.g., "0x00A879CF")

.PARAMETER Refresh
    Force re-download of the XML file from GitHub

.EXAMPLE
    .\npi-lookup.ps1 -Search "vsync"

.EXAMPLE
    .\npi-lookup.ps1 -Id "0x00A879CF"

.EXAMPLE
    .\npi-lookup.ps1 -Search "fast" -Refresh
#>

param(
    [string]$Search,
    [string]$Id,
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

    # Re-download if cache is older than 7 days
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

function Format-SettingOutput($setting) {
    $name = $setting.UserfriendlyName
    $hexId = $setting.HexSettingID
    $decId = Convert-HexToDecimal $hexId

    Write-Host "`n$('=' * 70)" -ForegroundColor DarkGray
    Write-Host "  $name" -ForegroundColor White
    Write-Host "  ID: $hexId ($decId)" -ForegroundColor Gray
    if ($setting.GroupName) {
        Write-Host "  Group: $($setting.GroupName)" -ForegroundColor Gray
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

            # Truncate long names
            if ($valueName.Length -gt 33) {
                $valueName = $valueName.Substring(0, 30) + "..."
            }

            Write-Host ("  {0,-35} {1,-14} {2}" -f $valueName, $valueHex, $valueDec)
        }
    }

    Write-Host ""
}

function Format-JsonSnippet($setting) {
    Write-Host "`n  JSON snippet for CuratedSettings.json:" -ForegroundColor Magenta
    Write-Host "  $('-' * 66)" -ForegroundColor DarkGray

    $hexId = $setting.HexSettingID
    $name = $setting.UserfriendlyName

    Write-Host "    {" -ForegroundColor White
    Write-Host "      `"hexId`": `"$hexId`"," -ForegroundColor White
    Write-Host "      `"name`": `"$name`"," -ForegroundColor White
    Write-Host "      `"description`": `"`"," -ForegroundColor White
    Write-Host "      `"category`": `"`"," -ForegroundColor White
    Write-Host "      `"defaultValue`": 0," -ForegroundColor White
    Write-Host "      `"values`": [" -ForegroundColor White

    $values = $setting.SettingValues.CustomSettingValue
    for ($i = 0; $i -lt $values.Count; $i++) {
        $v = $values[$i]
        $dec = Convert-HexToDecimal $v.HexValue
        $comma = if ($i -lt $values.Count - 1) { "," } else { "" }
        Write-Host "        { `"value`": $dec, `"name`": `"$($v.UserfriendlyName)`" }$comma" -ForegroundColor White
    }

    Write-Host "      ]" -ForegroundColor White
    Write-Host "    }" -ForegroundColor White
    Write-Host ""
}

# Main
if (-not $Search -and -not $Id) {
    Write-Host @"

NPI Setting Lookup Tool
=======================

Usage:
  .\npi-lookup.ps1 -Search <term>     Search settings by name
  .\npi-lookup.ps1 -Id <hex>          Lookup by exact ID (e.g., 0x00A879CF)
  .\npi-lookup.ps1 -Refresh           Force re-download from GitHub

Examples:
  .\npi-lookup.ps1 -Search "vsync"
  .\npi-lookup.ps1 -Search "power management"
  .\npi-lookup.ps1 -Id "0x00A879CF"
  .\npi-lookup.ps1 -Search "dlss" -Refresh

"@ -ForegroundColor Cyan
    exit 0
}

$xml = Get-NpiXml
$settings = $xml.CustomSettingNames.Settings.CustomSetting

$results = @()

if ($Id) {
    $normalizedId = $Id.ToUpper()
    if (-not $normalizedId.StartsWith("0X")) {
        $normalizedId = "0x$normalizedId"
    }
    $results = $settings | Where-Object { $_.HexSettingID -eq $normalizedId }
}
elseif ($Search) {
    $searchLower = $Search.ToLower()
    $results = $settings | Where-Object {
        ($_.UserfriendlyName -and $_.UserfriendlyName.ToLower().Contains($searchLower)) -or
        ($_.HexSettingID -and $_.HexSettingID.ToLower().Contains($searchLower))
    }
}

if ($results.Count -eq 0) {
    Write-Host "No settings found." -ForegroundColor Yellow
    exit 0
}

Write-Host "`nFound $($results.Count) setting(s):" -ForegroundColor Green

foreach ($setting in $results) {
    Format-SettingOutput $setting
    Format-JsonSnippet $setting
}
