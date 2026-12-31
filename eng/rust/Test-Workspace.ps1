#Requires -Version 7.4
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = [IO.Path]::GetFullPath('../..', $PSScriptRoot)
Push-Location (Join-Path $root 'src/rust')
try {
    cargo fmt --all -- --check
    cargo clippy --workspace --all-targets --all-features --locked -- -D warnings
    cargo test --workspace --all-features --locked
    cargo build --workspace --locked

    $schema = Join-Path $root 'rules/rust/configuration.schema.json'
    $shop = 'crates/archprecept-analyzers-core/tests/fixtures/shop'
    foreach ($name in 'archprecept.json', 'roles.json', 'clean.json') {
        $json = Get-Content -LiteralPath "$shop/$name" -Raw
        if (!(Test-Json -Json $json -SchemaFile $schema)) { throw "Invalid example: $name" }
    }
    $coverage = & "$root/tests/conformance/Get-RuleCoverage.ps1"
    $coverage | Group-Object dotnet, rust | Format-Table Name, Count
} finally {
    Pop-Location
}
