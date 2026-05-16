<#
.SYNOPSIS
    Downloads and patches NvapiDrsWrapper from NVIDIA Profile Inspector

.DESCRIPTION
    Fetches the latest NVAPI wrapper code from NPI's GitHub repository and patches
    it for use in the NoVidiaApp.Native project.

.PARAMETER Force
    Overwrite existing files without prompting

.EXAMPLE
    .\update-nvapi-wrapper.ps1

.EXAMPLE
    .\update-nvapi-wrapper.ps1 -Force
#>

param(
    [switch]$Force
)

$ErrorActionPreference = "Stop"

$BaseUrl = "https://raw.githubusercontent.com/Orbmu2k/nvidiaProfileInspector/master/nspector/Native"
$TargetDir = Join-Path $PSScriptRoot "..\src\NoVidiaApp.Native"

$LicenseHeader = @"
// =============================================================================
// {0}
//
// Original source: NVIDIA Profile Inspector
// https://github.com/Orbmu2k/nvidiaProfileInspector
//
// The MIT License (MIT)
// Copyright (c) 2016 Orbmu2k
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.
// =============================================================================

"@

$Files = @(
    @{
        Url = "$BaseUrl/NVAPI/NvapiDrsWrapper.cs"
        Target = "NvapiDrsWrapper.cs"
        Patches = @(
            @{ Old = "namespace nspector.Native.NVAPI2"; New = "namespace NoVidiaApp.Native" }
            # Make NVDRS_PROFILE public (needed by NvApiSession)
            @{ Old = "internal struct NVDRS_PROFILE"; New = "public struct NVDRS_PROFILE" }
            # Make NVDRS_GPU_SUPPORT public (used by NVDRS_PROFILE)
            @{ Old = "public enum NVDRS_GPU_SUPPORT"; New = "public enum NVDRS_GPU_SUPPORT" }
        )
        AddLicense = $true
    },
    @{
        Url = "$BaseUrl/NativeArrayHelper.cs"
        Target = "NativeArrayHelper.cs"
        Patches = @(
            @{ Old = "namespace nspector.Native"; New = "namespace NoVidiaApp.Native" }
        )
        AddLicense = $true
    }
)

function Download-File($url, $outPath) {
    Write-Host "  Downloading from: $url" -ForegroundColor Gray
    $response = Invoke-WebRequest -Uri $url -UseBasicParsing
    [System.IO.File]::WriteAllText($outPath, $response.Content, [System.Text.Encoding]::UTF8)
}

function Apply-Patches($filePath, $patches) {
    $content = Get-Content $filePath -Raw

    foreach ($patch in $patches) {
        if ($content.Contains($patch.Old)) {
            $content = $content.Replace($patch.Old, $patch.New)
            Write-Host "    Patched: $($patch.Old.Substring(0, [Math]::Min(50, $patch.Old.Length)))..." -ForegroundColor DarkGray
        }
    }

    [System.IO.File]::WriteAllText($filePath, $content, [System.Text.Encoding]::UTF8)
}

function Add-LicenseHeader($filePath, $fileName) {
    $content = Get-Content $filePath -Raw
    # Remove BOM if present
    $content = $content -replace '^\xEF\xBB\xBF', ''
    $content = $content.TrimStart()

    $header = $LicenseHeader -f $fileName
    $newContent = $header + $content

    [System.IO.File]::WriteAllText($filePath, $newContent, [System.Text.Encoding]::UTF8)
}

# Header
Write-Host ""
Write-Host "NVAPI Wrapper Updater" -ForegroundColor Cyan
Write-Host "=====================" -ForegroundColor Cyan
Write-Host "Source: NVIDIA Profile Inspector (GitHub)" -ForegroundColor Gray
Write-Host "Target: $TargetDir" -ForegroundColor Gray
Write-Host ""

# Check target directory exists
if (-not (Test-Path $TargetDir)) {
    Write-Host "Error: Target directory not found: $TargetDir" -ForegroundColor Red
    exit 1
}

# Check for existing files
$existingFiles = @()
foreach ($file in $Files) {
    $targetPath = Join-Path $TargetDir $file.Target
    if (Test-Path $targetPath) {
        $existingFiles += $file.Target
    }
}

if ($existingFiles.Count -gt 0 -and -not $Force) {
    Write-Host "The following files already exist:" -ForegroundColor Yellow
    foreach ($f in $existingFiles) {
        Write-Host "  - $f" -ForegroundColor Yellow
    }
    Write-Host ""
    $response = Read-Host "Overwrite? (y/N)"
    if ($response -ne "y" -and $response -ne "Y") {
        Write-Host "Aborted." -ForegroundColor Red
        exit 0
    }
    Write-Host ""
}

# Download and patch each file
foreach ($file in $Files) {
    $targetPath = Join-Path $TargetDir $file.Target

    Write-Host "Processing $($file.Target)..." -ForegroundColor White

    try {
        # Download
        Download-File $file.Url $targetPath
        Write-Host "  Downloaded successfully" -ForegroundColor Green

        # Apply patches
        if ($file.Patches.Count -gt 0) {
            Write-Host "  Applying patches..." -ForegroundColor Gray
            Apply-Patches $targetPath $file.Patches
            Write-Host "  Patched successfully" -ForegroundColor Green
        }

        # Add license header
        if ($file.AddLicense) {
            Write-Host "  Adding MIT license header..." -ForegroundColor Gray
            Add-LicenseHeader $targetPath $file.Target
            Write-Host "  License header added" -ForegroundColor Green
        }
    }
    catch {
        Write-Host "  Error: $_" -ForegroundColor Red
        exit 1
    }

    Write-Host ""
}

Write-Host "Done! Files updated successfully." -ForegroundColor Green
Write-Host ""
Write-Host "Next steps:" -ForegroundColor Cyan
Write-Host "  1. Review the changes: git diff src/NoVidiaApp.Native/" -ForegroundColor Gray
Write-Host "  2. Build the project: dotnet build" -ForegroundColor Gray
Write-Host "  3. Test the application" -ForegroundColor Gray
Write-Host ""
