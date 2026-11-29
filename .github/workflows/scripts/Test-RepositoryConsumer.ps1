param(
    [Parameter(Mandatory)][string[]]$Hive,
    [Parameter(Mandatory)][int]$SdkMajor,
    [Parameter(Mandatory)][string]$Version
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$directory = Join-Path (Get-Location) 'layered'
$argsForTemplate = @('ap-repo-config', '--profiles', 'core,web-api,adapters,delivery', '--naming-conventions', 'false', '-o', $directory)
$listing = dotnet new list ap-repo-config @Hive | Out-String
if ($listing -notmatch 'ap-repo-config') { throw 'Missing repository template in the installed package.' }
dotnet new ap-repo-config --help @Hive | Out-Host
dotnet new @argsForTemplate --dry-run @Hive
if (Test-Path "$directory/Directory.Build.props") { throw 'Repository template dry run wrote props.' }
dotnet new @argsForTemplate @Hive
Push-Location $directory
try {
    [xml]$props = Get-Content Directory.Build.props -Raw
    if ($Version -cnotin @($props.Project.PropertyGroup.ArchPreceptVersion)) { throw 'Incorrect analyzer version in generated props.' }
    Add-Content Directory.Build.props '<!-- Consumer customization -->'
    $before = Get-FileHash Directory.Build.props
    $PSNativeCommandUseErrorActionPreference = $false
    $conflict = dotnet new @argsForTemplate @Hive 2>&1 | Out-String
    $exit = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if ($exit -eq 0 -or (Get-FileHash Directory.Build.props).Hash -ne $before.Hash) { throw "Template overwrote existing props: $conflict" }
    $global:LASTEXITCODE = 0

    $projects = @('Domain', 'Application', 'Infrastructure', 'Delivery')
    dotnet new sln -n Adoption
    $solution = (Get-ChildItem -File -Filter 'Adoption.sln*').FullName
    foreach ($project in $projects) {
        $null = New-Item -ItemType Directory -Path $project
        $references = switch ($project) {
            Application { '<ProjectReference Include="../Domain/Domain.csproj" />' }
            Infrastructure { '<ProjectReference Include="../Application/Application.csproj" />' }
            Delivery { '<ProjectReference Include="../Application/Application.csproj" /><FrameworkReference Include="Microsoft.AspNetCore.App" />' }
        }
        "<Project Sdk='Microsoft.NET.Sdk'><PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>$references</ItemGroup></Project>" |
            Set-Content "$project/$project.csproj"
        dotnet sln $solution add "$project/$project.csproj"
    }
    'namespace Shop; public interface IOutbox { } public interface IPricing { }' | Set-Content Application/Ports.cs
    @'
<ArchPrecept version="1" layer="infrastructure">
  <Role name="outbox-port" metadataName="Shop.IOutbox" assembly="Application" />
  <Role name="db-context" metadataName="Shop.StorageContext" assembly="Infrastructure" />
</ArchPrecept>
'@ | Set-Content Infrastructure/archprecept.project.xml
    @'
<ArchPrecept version="1" layer="delivery">
  <Role name="domain-service" metadataName="Shop.IPricing" assembly="Application" />
</ArchPrecept>
'@ | Set-Content Delivery/archprecept.project.xml
    @('is_global = true', 'dotnet_diagnostic.APDDD0002.severity = warning') | Set-Content .globalconfig
    @'
root = true
[*.cs]
dotnet_diagnostic.APDDD1020.severity = error
dotnet_diagnostic.APDDD1024.severity = error
'@ | Set-Content .editorconfig
    $adapter = 'namespace Shop; public sealed class StorageContext { } public sealed class Store : IOutbox { public StorageContext Context => new(); }'
    $worker = @'
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
namespace Shop;
[ApiController] public sealed class PricesController : ControllerBase { }
public sealed class PriceWorker : BackgroundService {
    public PriceWorker(IPricing pricing) { }
    protected override Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
}
'@
    $adapter | Set-Content Infrastructure/Store.cs
    $worker | Set-Content Delivery/Worker.cs
    dotnet restore $solution
    $build = @('build', $solution, '-c', 'Release', '--no-restore', '-p:ErrorLog=scope.sarif')
    $PSNativeCommandUseErrorActionPreference = $false
    $failure = dotnet @build 2>&1 | Out-String
    $exit = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if ($exit -eq 0 -or $failure -notmatch 'error APDDD1020' -or $failure -notmatch 'error APDDD1024' -or
        $failure -match '(CS8032|CS9057|AD0001|APDDD0001)|error CS\d+') { throw "Missing outward boundary enforcement: $failure" }
    $global:LASTEXITCODE = 0
    $adapter.Replace('public StorageContext Context', 'private StorageContext Context') | Set-Content Infrastructure/Store.cs
    $worker.Replace('    public PriceWorker(IPricing pricing) { }', '') | Set-Content Delivery/Worker.cs
    dotnet @build -t:Rebuild
    foreach ($project in $projects) {
        $libraries = (Get-Content "$project/obj/project.assets.json" -Raw | ConvertFrom-Json).libraries.PSObject.Properties.Name
        if ("ArchPrecept.Analyzers.Core/$Version" -notin $libraries -or $libraries -match '^ArchPrecept\.Contracts\.') {
            throw "Unexpected installed packages for $project."
        }
        $results = (Get-Content "$project/scope.sarif" -Raw | ConvertFrom-Json).runs[0].results
        $scopes = @($results | Where-Object ruleId -eq 'APDDD0002' | ForEach-Object { $_.properties.customProperties } |
            Where-Object { $_.scopeKind -eq 'assembly' -and $_.assembly -ceq $project })
        if ($scopes.Count -ne 1 -or $scopes[0].status -eq 'not-evaluated') { throw "Missing valid assembly scope for $project." }
        if ($project -in 'Infrastructure','Delivery' -and $scopes[0].layer -cne $project.ToLowerInvariant()) { throw "Incorrect layer for $project." }
    }
    Write-Host "SDK $SdkMajor verified repository-wide installation, four assembly records and repaired adapter and worker diagnostics."
} finally { Pop-Location }
