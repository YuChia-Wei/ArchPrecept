#Requires -Version 7.0
<#
.SYNOPSIS
Joins rule definitions to the mechanisms available in each language.
.DESCRIPTION
Returns one row per rule. The coverage values describe implementation scope.
They do not mean that a consumer selected a role or that a scan passed.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath('../..', $PSScriptRoot)
$rules = Join-Path $root 'rules'

function Read-ValidatedRuleFile([string] $Name, [string] $Schema) {
    $settings = [Xml.XmlReaderSettings]::new()
    $settings.ValidationType = [Xml.ValidationType]::Schema
    $settings.XmlResolver = $null
    $null = $settings.Schemas.Add($null, (Join-Path $rules $Schema))
    $reader = [Xml.XmlReader]::Create((Join-Path $rules $Name), $settings)
    try {
        $xml = [xml]::new()
        $xml.Load($reader)
        return $xml.DocumentElement
    } finally {
        $reader.Dispose()
    }
}

$catalog = Read-ValidatedRuleFile 'catalog.xml' 'catalog.xsd'
$ids = [Collections.Generic.HashSet[string]]::new([string[]]$catalog.Rule.diagnostic)
$index = @{}
foreach ($language in 'dotnet', 'rust') {
    $bindings = Read-ValidatedRuleFile "$language/bindings.xml" 'bindings.xsd'
    if ($bindings.language -cne $language) { throw "Expected $language bindings." }
    $byId = [Collections.Generic.Dictionary[string, object]]::new()
    foreach ($binding in $bindings.Binding) {
        $id = $binding.diagnostic
        if (!$ids.Contains($id)) { throw "Unknown $language diagnostic $id." }
        foreach ($file in $binding.implementation, $binding.tests) {
            if (!(Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) {
                throw "Missing $language source for $id at $file."
            }
        }
        $byId.Add($id, $binding)
    }
    $index[$language] = $byId
}

$schema = Get-Content -LiteralPath "$rules/rust/configuration.schema.json" -Raw | ConvertFrom-Json
$selectable = [string[]]$schema.properties.rules.items.enum
if (!([Collections.Generic.HashSet[string]]::new($selectable)).SetEquals($index.rust.Keys)) {
    throw 'Rust configuration and bindings disagree about selectable diagnostics.'
}

$profiles = [Collections.Generic.HashSet[string]]::new([string[]]$schema.properties.profiles.items.enum)
if (!$profiles.SetEquals([string[]]($catalog.Rule.profiles -split ','))) {
    throw 'Rust configuration and catalog disagree about selectable profiles.'
}

foreach ($rule in $catalog.Rule) {
    $id = $rule.diagnostic
    $row = [ordered]@{
        ruleId = $rule.id
        diagnostic = $id
        title = $rule.title
        severity = $rule.severity
        roles = $rule.roles
        profiles = $rule.profiles
    }
    foreach ($language in 'dotnet', 'rust') {
        $byId = $index[$language]
        if ($byId.ContainsKey($id)) {
            $row[$language] = $byId[$id].coverage
            $row["${language}Mechanism"] = $byId[$id].mechanism
        } else {
            $row[$language] = 'not-implemented'
            $row["${language}Mechanism"] = $null
        }
    }
    [pscustomobject]$row
}
