param(
    [Parameter(Mandatory)][string] $ScratchRoot,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')]
    [string] $CandidateVersion
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = [IO.Path]::GetFullPath('../../..', $PSScriptRoot)
$work = Join-Path ([IO.Path]::GetFullPath($ScratchRoot)) ([guid]::NewGuid().ToString('N'))
$output = [IO.Path]::GetFullPath($OutputDirectory)
$docfx = Join-Path $repo '.github/workflows/docfx'

if ((Test-Path -LiteralPath $output) -and
    (!(Test-Path -LiteralPath $output -PathType Container) -or (Get-ChildItem -LiteralPath $output -Force))) {
    throw "Use a new or empty output directory: $output"
}

Push-Location $repo
try {
    $commit = git rev-parse --verify HEAD
    $releases = [ordered]@{}
    foreach ($line in Get-Content -LiteralPath "$docfx/versions.txt") {
        $version = $line.Trim()
        if (!$version -or $version.StartsWith('#')) { continue }
        if ($version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') {
            throw "Invalid documentation release version: $version"
        }
        $tag = "refs/tags/v$version"
        $tagObject = git rev-parse --verify "${tag}^{tag}"
        $releaseCommit = git rev-parse --verify "${tagObject}^{commit}"
        $releases.Add($version, $releaseCommit)
    }

    if ($CandidateVersion -and $releases.Contains($CandidateVersion)) {
        throw "Version $CandidateVersion is already registered in versions.txt."
    }

    $publishedVersions = @($releases.Keys)
    $stableVersion = if ($CandidateVersion) { $CandidateVersion } elseif ($publishedVersions.Count) { $publishedVersions[-1] }
    & "$docfx/Build-Docset.ps1" -ScratchDirectory "$work/current" -OutputDirectory $output -SourceCommit $commit `
        -StableVersion $stableVersion -PublishedVersions $publishedVersions -Candidate:([bool]$CandidateVersion)

    foreach ($version in $publishedVersions) {
        $releaseCommit = $releases[$version]
        $archive = Join-Path $work "v$version.zip"
        $releaseRoot = Join-Path $work "v$version"

        # Run each release's own builder, tool manifest, and sources together.
        git archive --format=zip --output=$archive $releaseCommit
        Expand-Archive -LiteralPath $archive -DestinationPath $releaseRoot

        # Share only the reading interface in the extracted copy. The release owns its
        # navigation, content, API generation, source links and DocFX version.
        $releaseTheme = Join-Path $releaseRoot '.github/workflows/docfx/theme'
        Copy-Item -Path "$docfx/theme/public/*" -Destination "$releaseTheme/public" -Recurse -Force
        Copy-Item -LiteralPath "$docfx/theme/token.json" -Destination $releaseTheme -Force

        & "$releaseRoot/.github/workflows/docfx/Build-Docset.ps1" -ScratchDirectory "$work/versions/$version" `
            -OutputDirectory "$output/versions/$version" -SourceCommit $releaseCommit -SiteVersion $version
    }

    if ($CandidateVersion) {
        & "$docfx/Build-Docset.ps1" -ScratchDirectory "$work/versions/$CandidateVersion" `
            -OutputDirectory "$output/versions/$CandidateVersion" -SourceCommit $commit -SiteVersion $CandidateVersion -Candidate
    }
} finally {
    Pop-Location
}
