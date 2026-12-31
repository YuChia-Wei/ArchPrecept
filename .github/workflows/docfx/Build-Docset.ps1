param(
    [Parameter(Mandatory)][string] $ScratchDirectory,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [Parameter(Mandatory)][string] $SourceCommit,
    [string] $SiteVersion,
    [string] $StableVersion,
    [string[]] $PublishedVersions,
    [switch] $Candidate
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = [IO.Path]::GetFullPath('../../..', $PSScriptRoot)
$docs = Join-Path $repo 'docs'
$docset = Join-Path $ScratchDirectory 'docset'
$assemblies = Join-Path $docset 'assemblies'
$build = Join-Path $ScratchDirectory 'build'

Push-Location $repo
try {
    dotnet tool restore --tool-manifest .config/dotnet-tools.json
    New-Item -ItemType Directory -Path $assemblies -Force | Out-Null
    Copy-Item -LiteralPath "$PSScriptRoot/docfx.json", "$PSScriptRoot/toc.yml", "$PSScriptRoot/theme" -Destination $docset -Recurse

    $configPath = Join-Path $docset 'docfx.json'
    $config = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
    $sitePath = ([uri]$config.build.sitemap.baseUrl).AbsolutePath.TrimEnd('/')

    $notice = if ($SiteVersion) {
        if ($Candidate) {
            "**$SiteVersion 候選文件預覽。** 文件取自本機工作樹，原始碼連結以 HEAD 提交為準。"
        } else {
            "**ArchPrecept $SiteVersion 固定版本手冊。**"
        }
    }
    if ($SiteVersion) {
        $config.build.sitemap.baseUrl += "/versions/$SiteVersion"
        $config | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $configPath
    }

    # Packages link to the release tag for files they do not ship. Pages links
    # to this docset's source commit, while keeping links to older releases.
    $sourceBase = 'https://github.com/YuChia-Wei/ArchPrecept/blob'
    $manualVersion = if ($SiteVersion) { $SiteVersion } else {
        ([xml](Get-Content -LiteralPath "$repo/Directory.Build.props" -Raw)).Project.PropertyGroup.Version
    }
    $taggedSource = '(?<=\]\()' + [regex]::Escape("$sourceBase/v$manualVersion/") + '(?=(?:src|tests|eng|samples/Products)/)'
    $rustGuides = [regex]::Escape("$sourceBase/main/docs/rust/")
    $stableLink = if ($StableVersion) {
        $label = if ($Candidate) { '穩定版入口預覽' } else { '穩定版手冊' }
        "[$label $StableVersion]($sitePath/stable/)"
    }
    foreach ($file in Get-ChildItem -LiteralPath $docs -File -Recurse) {
        $relative = [IO.Path]::GetRelativePath($docs, $file.FullName)
        if ($relative -ceq 'README.md') { $relative = 'manual.md' }
        $target = Join-Path $docset $relative
        New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
        if ($file.Extension -ne '.md') {
            Copy-Item -LiteralPath $file.FullName -Destination $target
            continue
        }
        $markdown = [IO.File]::ReadAllText($file.FullName)
        $markdown = [regex]::Replace($markdown, $taggedSource + '(?<area>src|tests|eng|samples)/(?:dotnet/)?', {
            param($match)
            $area = $match.Groups['area'].Value
            $language = if ($area -ne 'samples') { 'dotnet/' }
            return "$sourceBase/$SourceCommit/$area/$language"
        })
        $markdown = $markdown.Replace("]($sourceBase/main/src/rust/", "]($sourceBase/$SourceCommit/src/rust/")
        # The NuGet packages omit the Rust guides. Keep those links usable on
        # GitHub and in the packages, and resolve them locally on Pages.
        $markdown = [regex]::Replace($markdown, '(?<=\]\()' + $rustGuides + '(?<guide>[\w-]+\.md)', {
            param($match)
            $guide = Join-Path $docs "rust/$($match.Groups['guide'].Value)"
            return [IO.Path]::GetRelativePath($file.DirectoryName, $guide).Replace('\', '/')
        })
        $markdown = [regex]::Replace($markdown, '(?<=\]\()(?<path>(?:\.\./)+[^\s#)]+)', {
            param($match)
            $path = [IO.Path]::GetFullPath($match.Value, $file.DirectoryName)
            $docsPath = [IO.Path]::GetRelativePath($docs, $path).Replace('\', '/')
            if (!$docsPath.StartsWith('../')) {
                if ($docsPath -ceq 'README.md') { return $match.Value -creplace 'README\.md$', 'manual.md' }
                return $match.Value
            }
            $repoPath = [IO.Path]::GetRelativePath($repo, $path).Replace('\', '/')
            return "$sourceBase/$SourceCommit/$repoPath"
        })
        if ($relative -ceq 'manual.md') {
            if ($notice) {
                $markdown = $markdown -replace '\A(# [^\r\n]+)', "`$1`n`n$notice"
            }
            if ($stableLink) {
                $markdown = $markdown -replace '\A(# [^\r\n]+)', "`$1`n`n$stableLink"
            }
        }
        [IO.File]::WriteAllText($target, $markdown)
    }

    # Keep the website landing page separate from the README shipped in the packages.
    $landingPage = Get-Content -LiteralPath "$PSScriptRoot/index.md" -Raw
    $landingPage = $landingPage.Replace('{{notice}}', [string]$notice).Replace('{{stable}}', [string]$stableLink)
    if ($PublishedVersions) {
        $landingPage += "`n## 官網固定手冊`n`n"
        foreach ($version in $PublishedVersions) {
            $landingPage += "- [ArchPrecept $version]($sitePath/versions/$version/)`n"
        }
    }
    [IO.File]::WriteAllText("$docset/index.md", $landingPage)

    if ($StableVersion) {
        $installGuide = if ($Candidate -or (git ls-tree --name-only "v$StableVersion" -- docs/dotnet/getting-started.md)) {
            'dotnet/getting-started.html'
        } else {
            'getting-started.html'
        }
        $title = if ($Candidate) { '穩定版入口預覽' } else { '穩定版手冊' }
        $introduction = if ($Candidate) {
            "ArchPrecept $StableVersion 候選文件，僅供發布前預覽。"
        } else {
            "ArchPrecept $StableVersion 已通過 NuGet.org 匿名安裝驗收。"
        }
        New-Item -ItemType Directory -Path "$docset/stable" | Out-Null
        @"
# $title

$introduction

- [ArchPrecept $StableVersion 固定版本手冊]($sitePath/versions/$StableVersion/)
- [ArchPrecept $StableVersion NuGet.org 安裝指南]($sitePath/versions/$StableVersion/$installGuide)
"@ | Set-Content -LiteralPath "$docset/stable/index.md"
        Add-Content -LiteralPath "$docset/toc.yml" -Value "`n- name: $title`n  href: stable/index.md"
    }

    # Generate API pages from the shipping contracts and their XML comments.
    $projects = Get-ChildItem -Path "$repo/src/dotnet/Contracts/*/*.csproj" -File
    foreach ($project in $projects) {
        $properties = @("-p:SourceRevisionId=$SourceCommit")
        if ($SiteVersion) { $properties += "-p:Version=$SiteVersion" }
        dotnet build $project.FullName --configuration Release --artifacts-path $build --nologo @properties
        $binary = Join-Path $build "bin/$($project.BaseName)/release/$($project.BaseName)"
        Copy-Item -LiteralPath "$binary.dll", "$binary.xml" -Destination $assemblies
    }
    dotnet tool run docfx -- "$docset/docfx.json" --output $OutputDirectory

    # Existing bookmarks point to the six guides at the site root. Keep
    # their query strings and fragments when moving to the .NET section.
    if (!$SiteVersion) {
        foreach ($guide in 'getting-started', 'package-usage', 'templates', 'architecture-testing', 'scope-report', 'aicf-stryker') {
            $destination = "dotnet/$guide.html"
            if (!(Test-Path -LiteralPath "$OutputDirectory/$destination" -PathType Leaf)) {
                throw "Missing guide: $destination"
            }
            @"
<!doctype html>
<html lang="zh-Hant">
<head>
<meta charset="utf-8">
<title>ArchPrecept .NET 使用指南</title>
<link rel="canonical" href="$destination">
<script>location.replace("$destination" + location.search + location.hash)</script>
<noscript><meta http-equiv="refresh" content="0;url=$destination"></noscript>
</head>
<body><a href="$destination">前往 .NET 使用指南</a></body>
</html>
"@ | Set-Content -LiteralPath "$OutputDirectory/$guide.html" -Encoding utf8NoBOM
        }
    }
} finally {
    Pop-Location
}
