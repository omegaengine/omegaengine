Param ($Version = "1.0.0-pre")
$ErrorActionPreference = "Stop"
pushd $PSScriptRoot

$gameTemplate = "$PSScriptRoot\frame-of-reference.xml.template"
$contentReferencePattern = '(<requires interface="https://omegaengine.de/feeds/frame-of-reference-content.xml" version=")([^"]+)(")'

# Returns $true if the content changed since the release of the content feed the game template references
function Test-ContentChanged {
    if ([IO.File]::ReadAllText($gameTemplate) -notmatch $contentReferencePattern) { throw "No <requires> element with a version for the content feed found in $gameTemplate." }
    $released = $Matches[2]

    # An earlier run for the same version already updated the reference
    if ($released -eq $Version) { return $true }

    # Releases are tagged with their plain version number
    git rev-parse --verify --quiet "refs/tags/$released" | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Tag '$released' not found, so unable to tell whether the content changed since that release. Building a new release to be safe."
        return $true
    }

    # Ignore files that are not packaged. CLAUDE.md is the former name of AGENTS.md.
    $paths = @(":(top)content") + ("AGENTS.md", "CLAUDE.md", "README.md" | ForEach-Object { ":(top,exclude,glob)**/$_" })

    # Compares against the working tree, so uncommitted changes count too
    git diff --quiet "refs/tags/$released" -- $paths
    if ($LASTEXITCODE -gt 1) { throw "git diff failed with exit code $LASTEXITCODE." }
    if ($LASTEXITCODE -eq 1) { return $true }

    $untracked = git ls-files --others --exclude-standard -- $paths
    if ($LASTEXITCODE -ne 0) { throw "git ls-files failed with exit code $LASTEXITCODE." }
    return [bool]$untracked
}

$buildContent = Test-ContentChanged
Write-Host "Building new feed releases: content=$buildContent"

$originalTemplate = [IO.File]::ReadAllText($gameTemplate)
$agentFiles = @()
try {
    if ($buildContent) {
        [IO.File]::WriteAllText($gameTemplate, ($originalTemplate -replace $contentReferencePattern, "`${1}$Version`${3}"))
    }

    # Compares against the last commit, to include uncommitted changes from an earlier run.
    # Done here rather than at the end, to avoid hiding the exit code of 0template.
    $uncommittedTemplate = git diff --name-only HEAD -- $gameTemplate
    if ($LASTEXITCODE -ne 0) { throw "git diff failed with exit code $LASTEXITCODE." }

    .\0template.ps1 frame-of-reference.xml.template version=$Version

    if ($buildContent) {
        # Temporarily move all AGENTS.md and README.md files out of the way to keep them out of packaged content
        $contentPath = (Get-Item ..\content).FullName
        $agentFilesPath = (New-Item ..\content_agents -ItemType Directory -Force).FullName
        Get-ChildItem $contentPath -Recurse -Force -File -Include AGENTS.md, README.md | ForEach-Object {
            $temporaryPath = Join-Path $agentFilesPath $_.FullName.Substring($contentPath.Length).TrimStart('\')
            New-Item (Split-Path $temporaryPath -Parent) -ItemType Directory -Force | Out-Null
            Move-Item $_.FullName $temporaryPath
            $agentFiles += [pscustomobject]@{ Original = $_.FullName; Temporary = $temporaryPath }
        }

        .\0template.ps1 frame-of-reference-content.xml.template version=$Version
    }
} finally {
    # Put files back where they belong
    foreach ($agentFile in $agentFiles) { Move-Item $agentFile.Temporary $agentFile.Original }
    if (Test-Path ..\content_agents) { Remove-Item ..\content_agents -Recurse -Force }

    # Pre-releases are not published, so don't keep references to them
    if ($Version -match '-') { [IO.File]::WriteAllText($gameTemplate, $originalTemplate) }
}

# Move output to local 0repo instance, if present
if (Test-Path ..\..\publishing\incoming) {
    mv *.xml ..\..\publishing\incoming\
    mv *.tar.zst ..\..\publishing\incoming\
}

# Pre-releases leave the template unchanged
if ($uncommittedTemplate -and $Version -notmatch '-') {
    Write-Host "`nThe template was changed. Commit it as part of the release:`n  $uncommittedTemplate" -ForegroundColor Yellow
}

popd
