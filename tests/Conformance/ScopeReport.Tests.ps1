# Run with Pester and ARCHPRECEPT_TEST_PACKAGE pointing at the candidate Analyzer nupkg.
Describe 'Packaged scope report' {
    It 'reports disabled only when all handwritten partial declarations disable the rule' {
        $root = (New-Item -ItemType Directory -Path (Join-Path (Get-Item TestDrive:\).FullName 'partial')).FullName
        [IO.Compression.ZipFile]::ExtractToDirectory($env:ARCHPRECEPT_TEST_PACKAGE, (Join-Path $root 'package'))
        $project = Join-Path $root 'Partial.csproj'
        @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ErrorLog>partial.sarif,version=2.1</ErrorLog></PropertyGroup>
  <ItemGroup>
    <Analyzer Include="package/analyzers/dotnet/cs/ArchPrecept.Analyzers.Core.dll"/>
    <AdditionalFiles Include="archprecept.project.xml"/>
    <Compile Remove="package/**/*.cs"/>
  </ItemGroup>
</Project>
'@ | Set-Content $project
        '<ArchPrecept version="1" profiles="ddd"><Role name="entity" metadataName="IEntity" assembly="Partial"/><Expected type="Order" role="entity"/></ArchPrecept>' | Set-Content (Join-Path $root 'archprecept.project.xml')
        'public interface IEntity {} public partial class Order : IEntity { public int State {get;set;} }' | Set-Content (Join-Path $root 'Order.cs')
        'public partial class Order {}' | Set-Content (Join-Path $root 'Quiet.cs')
        '[System.CodeDom.Compiler.GeneratedCode("example","1")] public partial class Order { public int Generated {get;set;} }' | Set-Content (Join-Path $root 'Order.g.cs')
        "is_global = true`ndotnet_diagnostic.APDDD0002.severity = warning" | Set-Content (Join-Path $root '.globalconfig')
        foreach ($case in @(@{ files='Quiet.cs'; status='applicable'; hits=1 }, @{ files='{Order,Quiet}.cs'; status='disabled'; hits=0 })) {
            "root = true`n[$($case.files)]`ndotnet_diagnostic.APDDD1025.severity = none" | Set-Content (Join-Path $root '.editorconfig')
            $build = dotnet build $project -t:Rebuild --nologo
            if ($LASTEXITCODE) { throw ($build -join "`n") }
            $rows = (Get-Content (Join-Path $root 'partial.sarif') -Raw | ConvertFrom-Json).runs[0].results
            $scope = $rows | Where-Object { $_.ruleId -eq 'APDDD0002' -and $_.properties.customProperties.diagnosticId -eq 'APDDD1025' }
            $hits = @($rows | Where-Object { $_.ruleId -eq 'APDDD1025' -and !$_.suppressions })
            if ($scope.properties.customProperties.status -ne $case.status -or $hits.Count -ne $case.hits) { throw "Unexpected partial coverage for $($case.files)" }
        }
    }
    It 'keeps local evaluation gaps, configuration failures and findings distinct' {
        $root = (Get-Item TestDrive:\).FullName
        $tool = Join-Path $PSScriptRoot '../../src/Conformance/Get-ArchPreceptReport.ps1'
        function Scope($kind, $status, $reason) {
            @{ruleId='APDDD0002'; properties=@{customProperties=@{
                scopeKind=$kind; status=$status; assembly='Model'; type='Price'; ruleId='AP-VO-001'; reason=$reason
            }}}
        }
        $manifest = Join-Path $root 'cases.json'
        $entries = foreach ($name in 'Model','Invalid','Outer') {
            @{project=$name; target='net8.0'; assembly=$name; sarif="$name.sarif"}
        }
        $entries | ConvertTo-Json | Set-Content $manifest
        $results = @(
            Scope 'assembly' 'configured' ''
            Scope 'type' 'applicable' ''
            Scope 'type' 'disabled' ''
            Scope 'type' 'not-applicable' ''
            Scope 'member' 'not-evaluated' 'Price.Amount: unknown wrapper'
            @{ruleId='CS8618'; level='warning'; message='unrelated'}
            foreach ($i in 1..7) { @{ruleId='APDDD1029'; level='warning'; message="clock read $i"} }
        )
        @{version='1.0.0'; runs=@(@{results=$results})} | ConvertTo-Json -Depth 9 | Set-Content (Join-Path $root 'Model.sarif')
        foreach ($name in 'Invalid','Outer') {
            $items = if ($name -eq 'Invalid') {
                Scope 'assembly' 'not-evaluated' 'Invalid XML'
                @{ruleId='APDDD0001'; message='Malformed profile'}
            } else { Scope 'assembly' 'no-recognized-roles' '' }
            @($items)[0].properties.customProperties.assembly = $name
            @{version='1.0.0'; runs=@(@{results=@($items)})} | ConvertTo-Json -Depth 9 | Set-Content (Join-Path $root "$name.sarif")
        }
        $report = & $tool $manifest -Format Json | ConvertFrom-Json
        if ($report.violationCount -ne 7 -or $report.targets[0].unevaluated[0].reason -ne 'Price.Amount: unknown wrapper') { throw 'Incorrect findings or lost member gap' }
        if ($report.targets[1].configurationErrors[0] -ne 'Malformed profile' -or $report.targets[2].status -ne 'no-recognized-roles') { throw 'Lost assembly evidence' }
        $text = & $tool $manifest | Out-String
        foreach ($expected in 'type disabled: 1','type not-applicable: 1','Price.Amount','Malformed profile','reported violations: 7') {
            if (!$text.Contains($expected)) { throw "Missing report detail: $expected" }
        }
    }
    It 'reads Roslyn SARIF <version>, keeps incomplete targets visible and reflects a corrected build' -TestCases @(@{version='1'}, @{version='2.1'}) {
        param($version)
        $root = (Get-Item TestDrive:\).FullName
        $root = (New-Item -Path (Join-Path $root "case-$version") -ItemType Directory).FullName
        $package = Join-Path $root 'package'
        [IO.Compression.ZipFile]::ExtractToDirectory($env:ARCHPRECEPT_TEST_PACKAGE, $package)
        $tool = Join-Path $package 'tools/Get-ArchPreceptReport.ps1'
        $project = Join-Path $root 'Orders.csproj'
        @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ErrorLog>orders.sarif,version=SARIF_VERSION</ErrorLog></PropertyGroup>
  <ItemGroup>
    <Analyzer Include="package/analyzers/dotnet/cs/ArchPrecept.Analyzers.Core.dll" />
    <AdditionalFiles Include="archprecept.project.xml" />
    <Compile Remove="package/**/*.cs" />
  </ItemGroup>
</Project>
'@.Replace('SARIF_VERSION', $version) | Set-Content $project
        '<ArchPrecept version="1" profiles="ddd"><Role name="entity" metadataName="IEntity" assembly="Orders" /></ArchPrecept>' |
            Set-Content (Join-Path $root 'archprecept.project.xml')
        "is_global = true`ndotnet_diagnostic.APDDD0002.severity = warning" | Set-Content (Join-Path $root '.globalconfig')
        $source = Join-Path $root 'Order.cs'
        $code = 'public interface IEntity {} public class Order : IEntity { public System.DateTime Created => System.DateTime.UtcNow; }'
        $code += "`n#pragma warning disable APDDD1029`npublic class HistoricalOrder : IEntity { public System.DateTime Created => System.DateTime.Now; }"
        $code | Set-Content $source
        $manifest = Join-Path $root 'targets.json'
        @(
            @{project='Orders'; assembly='Orders'; target='net10.0'; sarif='orders.sarif'}
            @{project='Orders'; assembly='Orders'; target='net8.0'; sarif='missing.sarif'}
            @{project='Other'; assembly='Other'; target='net10.0'; sarif='empty.sarif'}
            @{project='Broken'; assembly='Broken'; target='net10.0'; sarif='broken.sarif'}
        ) | ConvertTo-Json | Set-Content $manifest
        '{"version":"1.0.0","runs":[{"results":[]}]}' | Set-Content (Join-Path $root 'empty.sarif')
        '{' | Set-Content (Join-Path $root 'broken.sarif')
        $build = dotnet build $project --nologo
        if ($LASTEXITCODE) { throw ($build -join "`n") }
        $report = & $tool $manifest -Format Json | ConvertFrom-Json
        if (($report.targets.status -join ',') -ne 'configured,missing-file,missing-summary,invalid-input') { throw ($report | ConvertTo-Json -Depth 8) }
        $hit = $report.targets[0].violations[0]
        if ($report.violationCount -ne 1 -or $hit.diagnostic -ne 'APDDD1029' -or $hit.severity -ne 'warning' -or $hit.line -ne 1 -or $hit.uri -notlike '*Order.cs' -or $hit.message -notlike '*UtcNow*') { throw 'Missing compiler finding or location' }
        $code.Replace('System.DateTime.UtcNow', 'default') | Set-Content $source
        $build = dotnet build $project --no-restore --nologo
        if ($LASTEXITCODE) { throw ($build -join "`n") }
        $report = & $tool $manifest -Format Json | ConvertFrom-Json
        if ($report.violationCount -ne 0 -or $report.targets[0].status -ne 'configured') { throw 'Incorrect result after removing clock read' }
    }
}
