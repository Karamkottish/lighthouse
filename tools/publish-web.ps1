# Publishes the Unity web build to GitHub Pages (docs/10-m10-ship-it.md, section 3).
#
# How: GitHub Pages serves a branch as a website. We keep the BUILT game on its own branch, "gh-pages", so "main"
# stays source code only (no 20 MB of generated files in its history). A temporary git worktree (a second checkout of
# the same repo in another folder) lets us update that branch without touching your working copy of main.
#
# Usage (after Lighthouse -> M10 · 2. Build for the web in Unity):
#   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\publish-web.ps1"
#   ... -DryRun           build the commit but don't push (to look first)
#   ... -BuildDir <path>  if your build is somewhere else
#
# One-time setup on GitHub after the first push: repository -> Settings -> Pages -> Source: "Deploy from a branch",
# Branch: gh-pages, folder: / (root) -> Save. The game appears at https://<user>.github.io/lighthouse/ a minute later.

param(
    [string]$BuildDir = "C:\Dev\Lighthouse\My project (1)\Builds\Web",
    [string]$Branch = "gh-pages",
    [switch]$DryRun
)

$ErrorActionPreference = "Continue"   # git writes progress to stderr; we check exit codes ourselves instead
$repo = Split-Path -Parent $PSScriptRoot
$work = Join-Path $env:TEMP "lighthouse-pages"

function Invoke-Git([string]$dir, [string[]]$gitArgs) {
    & git -C $dir @gitArgs
    if ($LASTEXITCODE -ne 0) { throw "git $($gitArgs -join ' ') failed ($LASTEXITCODE)" }
}

if (-not (Test-Path (Join-Path $BuildDir "index.html"))) {
    Write-Error "No web build in '$BuildDir'. In Unity run: Lighthouse -> M10 · 2. Build for the web."
    exit 1
}

try {
    # A leftover worktree from an earlier run? Remove it first.
    if (Test-Path $work) {
        & git -C $repo worktree remove --force $work | Out-Null
        if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    }
    & git -C $repo worktree prune | Out-Null

    $remoteBranch = & git -C $repo ls-remote --heads origin $Branch
    if ($remoteBranch) {
        Invoke-Git $repo @("fetch", "origin", $Branch)
        Invoke-Git $repo @("worktree", "add", "-B", $Branch, $work, "origin/$Branch")
    } else {
        # First publish: an "orphan" branch that shares no history with main.
        Invoke-Git $repo @("worktree", "add", "--detach", $work)
        Invoke-Git $work @("checkout", "--orphan", $Branch)
        & git -C $work rm -rf --quiet . | Out-Null
    }

    # Mirror the build into the worktree (/MIR also deletes files from older builds). Never touch git's own ".git" file.
    robocopy $BuildDir $work /MIR /XD .git /XF .git /NJH /NJS /NP /NFL /NDL | Out-Host
    if ($LASTEXITCODE -ge 8) { throw "Copying the build failed (robocopy $LASTEXITCODE)" }

    # .nojekyll: tell GitHub Pages to serve the files as they are (no Jekyll processing of folders/files).
    New-Item -ItemType File -Force (Join-Path $work ".nojekyll") | Out-Null
    # Build output is served byte-for-byte: never let git convert line endings in it (Windows' autocrlf would).
    Set-Content -Path (Join-Path $work ".gitattributes") -Value "* -text" -Encoding ascii

    Invoke-Git $work @("add", "-A")
    & git -C $work diff --cached --quiet
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Nothing changed since the last publish."
    } else {
        Invoke-Git $work @("commit", "-q", "-m", "Publish web build $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
        if ($DryRun) {
            Write-Host "Dry run: committed to $Branch in $work but NOT pushed."
        } else {
            Invoke-Git $work @("push", "origin", $Branch)
            $url = (& git -C $repo remote get-url origin) -replace '^https://github.com/([^/]+)/([^/.]+)(\.git)?$', 'https://$1.github.io/$2/'
            Write-Host ""
            Write-Host "Published to the '$Branch' branch."
            Write-Host "First time only: GitHub -> Settings -> Pages -> Deploy from a branch -> $Branch / (root)."
            Write-Host "Play it at: $url  (give GitHub a minute)"
        }
    }
}
catch {
    Write-Error $_
    exit 1
}
finally {
    if (-not $DryRun -and (Test-Path $work)) { & git -C $repo worktree remove --force $work | Out-Null }
}
exit 0
