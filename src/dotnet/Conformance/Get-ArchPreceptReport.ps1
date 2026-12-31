#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][string]$Manifest,
    [ValidateSet('Text', 'Json')][string]$Format = 'Text'
)

$ErrorActionPreference = 'Stop'

function Read-TargetReport($entry, $path, $ruleIds) {
    $report = [ordered]@{
        project = $entry.project
        target = $entry.target
        assembly = $entry.assembly
        sarif = $path
        status = 'missing-summary'
        reason = ''
        configuration = 'unknown'
        roleRecognition = 'unknown'
        layer = $null
        profiles = $null
        roles = $null
        scopes = @()
        details = @()
        unevaluated = @()
        configurationErrors = @()
        violations = @()
    }
    if (![IO.File]::Exists($path)) {
        $report.status = 'missing-file'
        return $report
    }
    $counts = @{}
    $summary = $null
    $details = [Collections.Generic.List[object]]::new()
    $observed = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $unknown = [Collections.Generic.List[object]]::new()
    $errorsFound = [Collections.Generic.List[string]]::new()
    $violations = [Collections.Generic.List[object]]::new()
    try {
        $log = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
        if ($log.version -notin '1.0.0', '2.1.0' -or $log.runs -isnot [array] -or $log.runs.Count -ne 1 -or $log.runs[0].results -isnot [array]) {
            throw 'Expected one Roslyn SARIF 1.0.0 or 2.1.0 compilation with a results array.'
        }
        $isVersion2 = $log.version -eq '2.1.0'
        foreach ($item in $log.runs[0].results) {
            if ($isVersion2) {
                $suppressed = $item.suppressions | Where-Object { $_ -and (!$_.status -or $_.status -eq 'accepted') } | Select-Object -First 1
                if ($suppressed) { continue }
            } elseif ($item.suppressionStates -contains 'suppressedInSource' -or $item.suppressionStates -contains 'suppressedExternally') { continue }
            $id = $item.ruleId
            if ($id -ceq 'APDDD0002') {
                $scope = $item.properties.customProperties
                if (!$scope.scopeKind -or !$scope.status) { throw 'Missing APDDD0002 scopeKind or status.' }
                if ($scope.scopeKind -eq 'assembly') {
                    if ($scope.assembly -cne $entry.assembly) {
                        throw "Expected assembly '$($entry.assembly)', found '$($scope.assembly)'."
                    }
                    if ($summary) { throw 'Multiple assembly summaries.' }
                    if ($scope.status -cnotin 'configured', 'no-recognized-roles', 'not-evaluated') {
                        throw "Unrecognized assembly status '$($scope.status)'."
                    }
                    $summary = $scope
                } else {
                    $details.Add($scope)
                    if ($scope.status -eq 'evaluated') {
                        if ($scope.scopeKind -cne 'member' -or !$scope.type -or !$ruleIds.Contains($scope.diagnosticId)) {
                            throw 'Incomplete APDDD0002 member evaluation evidence.'
                        }
                        [void]$observed.Add(($scope.diagnosticId, $scope.type -join [char]0))
                    }
                }
                $counts["$($scope.scopeKind)/$($scope.status)"]++
                if ($scope.status -eq 'not-evaluated') { $unknown.Add($scope) }
            } elseif ($id -ceq 'APDDD0001') {
                $message = if ($isVersion2) { $item.message.text } else { $item.message }
                $errorsFound.Add($message)
            } elseif ($id -and $ruleIds.Contains($id)) {
                $location = $item.locations | Select-Object -First 1
                if ($isVersion2) {
                    $uri = $location.physicalLocation.artifactLocation.uri
                    $region = $location.physicalLocation.region
                    $message = $item.message.text
                } else {
                    $uri = $location.resultFile.uri
                    $region = $location.resultFile.region
                    $message = $item.message
                }
                $finding = $item.properties.customProperties
                if ($finding.type -and $finding.diagnosticId -ceq $id -and $finding.status -ceq 'failed') {
                    [void]$observed.Add(($id, $finding.type -join [char]0))
                }
                $violations.Add([ordered]@{
                    diagnostic = $id
                    type = $finding.type
                    ruleId = $finding.ruleId
                    role = $finding.role
                    roleEvidence = $finding.roleEvidence
                    severity = $item.level
                    message = $message
                    uri = $uri
                    line = $region.startLine
                    column = $region.startColumn
                })
            }
        }
    } catch {
        $report.status = 'invalid-input'
        $report.reason = $_.Exception.Message
        return $report
    }
    if ($summary) {
        $report.status = $summary.status
        $report.reason = $summary.reason
        $report.configuration = if ($summary.status -eq 'not-evaluated') { 'invalid' } else { 'loaded' }
        $report.roleRecognition = switch ($summary.status) {
            'configured' { 'recognized' }
            'no-recognized-roles' { 'none' }
            default { 'unknown' }
        }
        $report.layer = $summary.layer
        $report.profiles = $summary.profiles
        $report.roles = $summary.roles
    }
    # Correlate only within this compilation. One observed check cannot close another member's gap.
    foreach ($row in $details) {
        $row.execution = switch ($row.status) {
            'applicable' {
                if ($row.scopeKind -ceq 'type' -and $observed.Contains(($row.diagnosticId, $row.type -join [char]0))) {
                    'observed'
                } else { 'unknown' }
            }
            'evaluated' { 'observed' }
            'not-applicable' { 'no-targets' }
            'disabled' { 'disabled' }
            'not-evaluated' { 'not-evaluated' }
            default { 'unknown' }
        }
    }
    $report.details = $details
    $report.scopes = @(foreach ($key in ($counts.Keys | Sort-Object)) {
        $kind, $status = $key.Split('/')
        [ordered]@{ scopeKind = $kind; status = $status; count = $counts[$key] }
    })
    $report.unevaluated = $unknown
    $report.configurationErrors = $errorsFound
    $report.violations = $violations
    return $report
}

$manifestPath = (Get-Item -LiteralPath $Manifest).FullName
$targets = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json -AsHashtable -NoEnumerate
if ($targets -isnot [array] -or !$targets.Count) { throw 'Expected a non-empty JSON array of compilation targets.' }
$ruleDirectory = Join-Path $PSScriptRoot '../rules'
if (!(Test-Path -LiteralPath $ruleDirectory)) { $ruleDirectory = Join-Path $PSScriptRoot '../../../rules' }
$catalog = [xml](Get-Content -LiteralPath (Join-Path $ruleDirectory 'catalog.xml') -Raw)
$bindings = [xml](Get-Content -LiteralPath (Join-Path $ruleDirectory 'dotnet/bindings.xml') -Raw)
$ruleIds = [Collections.Generic.HashSet[string]]::new([string[]]$bindings.RuleBindings.Binding.diagnostic)
if ($bindings.RuleBindings.language -cne 'dotnet' -or !$ruleIds.Count -or
    !$ruleIds.IsSubsetOf([string[]]$catalog.RuleCatalog.Rule.diagnostic)) {
    throw 'The .NET bindings do not match the rule catalog.'
}
$paths = [Collections.Generic.HashSet[string]]::new($(if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal }))
$keys = [Collections.Generic.HashSet[string]]::new()
$reports = @(foreach ($entry in $targets) {
    foreach ($field in 'project', 'assembly', 'target', 'sarif') {
        if ($entry.$field -isnot [string] -or [string]::IsNullOrWhiteSpace($entry.$field)) { throw "Missing or invalid manifest field '$field'." }
    }
    $path = [IO.Path]::GetFullPath($entry.sarif, [IO.Path]::GetDirectoryName($manifestPath))
    if (!$paths.Add($path) -or !$keys.Add(($entry.project, $entry.target -join [char]0))) {
        throw "Duplicate target or SARIF path for $($entry.project) ($($entry.target))."
    }
    Read-TargetReport $entry $path $ruleIds
})
$total = 0
foreach ($report in $reports) { $total += $report.violations.Count }
if ($Format -eq 'Json') {
    [ordered]@{ schemaVersion = 2; targetCount = $reports.Count; violationCount = $total; targets = $reports } | ConvertTo-Json -Depth 16
} else {
    foreach ($report in $reports) {
        "$($report.project) [$($report.target)] $($report.assembly): $($report.status) $($report.reason)"
        "  SARIF: $($report.sarif)"
        "  Configuration: $($report.configuration)  Role recognition: $($report.roleRecognition)  Roles: $($report.roles)  Profiles: $($report.profiles)  Layer: $($report.layer)"
        foreach ($row in $report.scopes) { "  $($row.scopeKind) $($row.status): $($row.count)" }
        foreach ($row in $report.details) {
            "  $($row.scopeKind) $($row.type) $($row.diagnosticId) $($row.ruleId) $($row.status)  execution=$($row.execution)"
            "    Role: $($row.role) $($row.roleEvidence) $($row.confidence)  Reason: $($row.reason)"
        }
        foreach ($message in $report.configurationErrors) { "  APDDD0001 $message" }
        foreach ($row in $report.violations) { "  $($row.diagnostic) $($row.severity) $($row.type) $($row.uri):$($row.line):$($row.column) $($row.message)" }
    }
    "Compilation targets: $($reports.Count); reported violations: $total"
}
