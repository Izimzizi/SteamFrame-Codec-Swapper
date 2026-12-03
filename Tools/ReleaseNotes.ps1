# Reads the "## Release notes" section of pull request descriptions (rules: CONTRIBUTING.md).
#   -Check -BodyFile body.md           fails when the section is missing or too thin
#   -Assemble -Repo o/r -From v1 -To <sha>   prints the notes of the pull requests merged in From..To
param(
    [switch]$Check,
    [string]$BodyFile,
    [switch]$Assemble,
    [string]$Repo,
    [string]$From,
    [string]$To = 'HEAD'
)
$ErrorActionPreference = 'Stop'

function Get-Notes([string]$body) {
    $text = [regex]::Replace("$body", '(?s)<!--.*?-->', '') -replace "`r", ''
    $match = [regex]::Match($text, '(?ms)^##[ \t]+Release notes[ \t]*$(.*?)(?=^##[ \t]|\z)')
    if ($match.Success) { $match.Groups[1].Value.Trim() } else { $null }
}

if ($Check) {
    $notes = Get-Notes (Get-Content -Raw -LiteralPath $BodyFile)
    $problem = if ($null -eq $notes) { 'there is no "## Release notes" section' }
        elseif (-not $notes) { 'the "## Release notes" section is empty' }
        elseif ($notes -match '^None\b') { if ($notes -notmatch '^None:\s*\S{3,}') { 'write "None: <reason>"' } }
        elseif ($notes.Length -lt 120) { "the release notes are only $($notes.Length) characters; say what changed, why, and what the user has to do" }
    if ($problem) { Write-Host "Release notes check failed: $problem. See CONTRIBUTING.md."; exit 1 }
    Write-Host 'Release notes look complete.'
    exit 0
}

if ($Assemble) {
    $commits = git log --reverse --format=%H "$From..$To"
    if ($LASTEXITCODE -ne 0) { throw "Cannot list commits $From..$To" }
    $seen = @{}
    $sections = foreach ($commit in $commits) {
        $pulls = gh api "repos/$Repo/commits/$commit/pulls" | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0) { throw "Cannot look up the pull request of $commit" }
        foreach ($pull in $pulls) {
            if (-not $pull.merged_at -or $pull.base.ref -ne 'main' -or $seen[$pull.number]) { continue }
            $seen[$pull.number] = $true
            $notes = Get-Notes $pull.body
            if ($notes -match '^None\b') { continue }
            # Pull requests from before this rule have no section: their title is all there is.
            if (-not $notes) { $notes = "- $($pull.title)" }
            "$notes`n`n([details]($($pull.html_url)))"
        }
    }
    if ($sections) { "## What's new`n`n" + ($sections -join "`n`n") } else { 'Maintenance release: no user-visible changes.' }
    "`n**Full changelog**: https://github.com/$Repo/compare/$From...$To"
}
