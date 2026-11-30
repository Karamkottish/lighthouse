# Copies the Lighthouse scripts and docs from this folder into a Unity project.
# It only adds or overwrites files and never deletes anything, so the .meta files
# Unity generated in the target are left untouched.
#
# Usage (works from any folder because it uses the full path):
#   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject C:\Dev\Lighthouse

param(
    [string]$UnityProject = "C:\Dev\Lighthouse"
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot

if (-not (Test-Path (Join-Path $UnityProject "Assets"))) {
    Write-Error "'$UnityProject' does not look like a Unity project (no Assets folder). Create it in Unity Hub first."
    exit 1
}

# robocopy /E = include subfolders. Exit codes 0-7 mean success.
foreach ($folder in @("Scripts", "Shaders", "UI", "WebGLTemplates", "Plugins")) {
    $src = Join-Path $repo "Assets\$folder"
    if (-not (Test-Path $src)) { continue }
    robocopy $src (Join-Path $UnityProject "Assets\$folder") /E /NJH /NJS /NP | Out-Host
    if ($LASTEXITCODE -ge 8) { Write-Error "Copying $folder failed ($LASTEXITCODE)"; exit 1 }
}

robocopy (Join-Path $repo "docs") (Join-Path $UnityProject "docs") /E /NJH /NJS /NP | Out-Host
if ($LASTEXITCODE -ge 8) { Write-Error "Copying docs failed ($LASTEXITCODE)"; exit 1 }

foreach ($f in @("README.md", ".gitignore")) {
    Copy-Item (Join-Path $repo $f) (Join-Path $UnityProject $f) -Force
}

Write-Host "Done. Switch to Unity and wait for the recompile; the Console should show no red errors."
exit 0
