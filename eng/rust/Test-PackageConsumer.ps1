#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $UnpackedDirectory,
    [Parameter(Mandatory)][string] $WorkDirectory,
    [Parameter(Mandatory)][string] $Version
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$unpacked = (Resolve-Path -LiteralPath $UnpackedDirectory).Path
$work = (New-Item -ItemType Directory -Path $WorkDirectory).FullName
$previousTarget = $env:CARGO_TARGET_DIR
$previousBuild = $env:CARGO_BUILD_BUILD_DIR
$core = 'archprecept-analyzers-core'
$contracts = 'domain', 'application', 'domain-event-sourcing', 'messaging', 'application-messaging' |
    ForEach-Object { "archprecept-contracts-$_" }

function Get-CratePatch([string] $Name) {
    $path = (Resolve-Path -LiteralPath "$unpacked/$Name-$Version").Path.Replace('\', '/')
    $quoted = ConvertTo-Json -InputObject $path -Compress
    "patch.crates-io.$Name.path = $quoted"
}

Push-Location $work
try {
    $env:CARGO_TARGET_DIR = Join-Path $work 'target'
    $env:CARGO_BUILD_BUILD_DIR = $env:CARGO_TARGET_DIR
    # Build the extracted CLI against the extracted core, not the checkout.
    $cli = "$unpacked/cargo-archprecept-$Version/Cargo.toml"
    cargo build --offline --config (Get-CratePatch $core) --manifest-path $cli
    $suffix = if ($IsWindows) { '.exe' } else { '' }
    $exe = "$env:CARGO_TARGET_DIR/debug/cargo-archprecept$suffix"
    if ((& $exe --version) -ne "cargo-archprecept $Version") { throw 'CLI version differs.' }
    $schema = & $exe schema | Out-String
    foreach ($mode in 'analyzer', 'contracts', 'combined') {
        $app = Join-Path $work $mode
        New-Item -ItemType Directory -Path "$app/src" | Out-Null
        Set-Location -LiteralPath $app
        $manifest = @()
        if ($mode -ne 'analyzer') { $manifest += $contracts | ForEach-Object { Get-CratePatch $_ } }
        if ($mode -ne 'contracts') { $manifest += Get-CratePatch $core }
        $manifest += '[package]', "name = `"sample-$mode`"", 'version = "0.0.0"', 'edition = "2024"', '[workspace]'
        if ($mode -ne 'analyzer') {
            Copy-Item -LiteralPath "$PSScriptRoot/consumer/contracts.rs" -Destination 'src/lib.rs'
            $manifest += '[dependencies]'
            $manifest += $contracts | ForEach-Object { "$_ = `"=$Version`"" }
            $policy = '{}'
        } else {
            Copy-Item -LiteralPath "$PSScriptRoot/consumer/custom.rs" -Destination 'src/lib.rs'
            $policy = '{"rules":["APDDD1029"],"roles":{"entity":["crate::Account"]}}'
        }
        if ($mode -ne 'contracts') {
            $manifest += '[dev-dependencies]', "$core = `"=$Version`""
            New-Item -ItemType Directory -Path tests | Out-Null
            Copy-Item -LiteralPath "$PSScriptRoot/consumer/architecture.rs" -Destination tests
        }
        $manifest | Set-Content -LiteralPath Cargo.toml -Encoding utf8NoBOM
        $policy | Set-Content -LiteralPath archprecept.json -Encoding utf8NoBOM
        if (!(Test-Json -Json $policy -Schema $schema)) { throw "Invalid consumer policy for $mode" }
        cargo test --offline --quiet
        $runtime = cargo tree --frozen -e normal --prefix none | Out-String
        if ($runtime -match '(?m)^(archprecept-analyzers-core|archrules|cargo-archprecept) ' -or
            ($mode -eq 'analyzer' -and $runtime -match 'archprecept-contracts-')) {
            throw "Unexpected runtime dependency for $mode"
        }
        $runtime | Set-Content runtime.txt
        if ($mode -eq 'contracts') { continue }
        # A deliberate positive case has exit status 1.
        $PSNativeCommandUseErrorActionPreference = $false
        $report = & $exe archprecept check . --json | ConvertFrom-Json
        $status = $LASTEXITCODE
        $PSNativeCommandUseErrorActionPreference = $true
        $activation = if ($mode -eq 'analyzer') { 'configuration' } else { 'contract' }
        $time = $report.checks | Where-Object { $_.diagnostic -eq 'APDDD1029' -and $_.activation -eq $activation }
        if ($status -ne 1 -or $time.findings.target -notcontains 'std::time::SystemTime::now') {
            throw "Packaged CLI did not detect the expected time read in $mode"
        }
    }
} finally {
    $env:CARGO_TARGET_DIR = $previousTarget
    $env:CARGO_BUILD_BUILD_DIR = $previousBuild
    Pop-Location
}
