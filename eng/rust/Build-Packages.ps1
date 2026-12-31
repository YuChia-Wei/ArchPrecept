#Requires -Version 7.4
<#
.SYNOPSIS
    Prepare and verify a local Rust release without registry credentials or uploads.
.DESCRIPTION
    Run Test-Workspace.ps1 first to populate the Cargo cache. Use a fresh
    output directory outside the source tree. The source workspace stays
    non-publishable. Only the isolated release workspace targets crates.io.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateNotNullOrEmpty()]
    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = [IO.Path]::GetFullPath('../..', $PSScriptRoot)
$source = Join-Path $root 'src/rust'
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw "Choose an unused output directory: $output" }
$stage = Join-Path $output 'workspace'
$packages = Join-Path $output 'packages'
$unpacked = Join-Path $output 'unpacked'
$previousTarget = $env:CARGO_TARGET_DIR
$previousBuild = $env:CARGO_BUILD_BUILD_DIR

function Assert-SameAsset([string] $Expected, [string] $Actual) {
    if ((Get-FileHash -LiteralPath $Expected).Hash -cne (Get-FileHash -LiteralPath $Actual).Hash) {
        throw "Asset differs from the source: $Actual"
    }
}

Push-Location $source
try {
    $env:CARGO_TARGET_DIR = Join-Path $output 'target'
    $env:CARGO_BUILD_BUILD_DIR = $env:CARGO_TARGET_DIR
    $metadata = cargo metadata --format-version 1 --no-deps --frozen | ConvertFrom-Json
    $versions = @($metadata.packages.version | Sort-Object -Unique)
    if ($versions.Count -ne 1) { throw 'Expected one Rust release version.' }
    $version = $versions[0]
    New-Item -ItemType Directory -Path $stage, $packages, $unpacked | Out-Null
    $manifest = Get-Content -LiteralPath 'Cargo.toml' -Raw
    if ($manifest -notmatch '(?m)^publish = false\r?$') { throw 'Expected a local-only source workspace.' }
    $manifest.Replace('publish = false', 'publish = ["crates-io"]') |
        Set-Content -LiteralPath "$stage/Cargo.toml" -NoNewline -Encoding utf8NoBOM
    Copy-Item -LiteralPath 'Cargo.lock' -Destination $stage
    $notices = 'LICENSE', 'NOTICE', 'THIRD-PARTY-NOTICES.md'
    foreach ($pkg in $metadata.packages) {
        $from = Split-Path -LiteralPath $pkg.manifest_path
        $to = New-Item -ItemType Directory -Path "$stage/crates/$($pkg.name)"
        Copy-Item -LiteralPath "$from/Cargo.toml", "$from/README.md", "$from/src" -Destination $to -Recurse
        if (Test-Path -LiteralPath "$from/build.rs") { Copy-Item -LiteralPath "$from/build.rs" -Destination $to }
        # Analyzer and CLI integration tests expect repository-only fixtures.
        if ($pkg.name -like 'archprecept-contracts-*' -and (Test-Path -LiteralPath "$from/tests")) {
            Copy-Item -LiteralPath "$from/tests" -Destination $to -Recurse
        }
        foreach ($name in $notices) { Copy-Item -LiteralPath "$root/$name" -Destination $to }
    }

    $core = 'archprecept-analyzers-core'
    $assets = 'rules/catalog.xml', 'rules/catalog.xsd', 'rules/bindings.xsd',
        'rules/rust/bindings.xml', 'rules/rust/configuration.schema.json'
    New-Item -ItemType Directory -Path "$stage/crates/$core/rules/rust" | Out-Null
    foreach ($asset in $assets) {
        Copy-Item -LiteralPath "$root/$asset" -Destination "$stage/crates/$core/$asset"
    }

    Set-Location -LiteralPath $stage
    cargo package --workspace --frozen
    $artifacts = foreach ($pkg in $metadata.packages) {
        $fullName = "$($pkg.name)-$version"
        $archive = "$packages/$fullName.crate"
        Copy-Item -LiteralPath "$env:CARGO_TARGET_DIR/package/$fullName.crate" -Destination $archive
        tar -xf $archive -C $unpacked
        $dir = "$unpacked/$fullName"
        foreach ($name in $notices) { Assert-SameAsset "$root/$name" "$dir/$name" }
        Assert-SameAsset "$stage/crates/$($pkg.name)/README.md" "$dir/README.md"
        if ($pkg.name -eq $core) {
            foreach ($asset in $assets) { Assert-SameAsset "$root/$asset" "$dir/$asset" }
        }
        [pscustomobject]@{
            name = $pkg.name
            version = $version
            file = "$fullName.crate"
            sha256 = (Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()
        }
    }
    $artifacts | ConvertTo-Json -AsArray | Set-Content "$packages/manifest.json" -Encoding utf8NoBOM
    & "$PSScriptRoot/Test-PackageConsumer.ps1" -UnpackedDirectory $unpacked -WorkDirectory "$output/consumer" -Version $version
    $artifacts
} finally {
    $env:CARGO_TARGET_DIR = $previousTarget
    $env:CARGO_BUILD_BUILD_DIR = $previousBuild
    Pop-Location
}
