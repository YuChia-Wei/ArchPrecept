param(
    [ValidateSet(8, 10)][int]$SdkMajor = 8,
    [string]$PackageDirectory = 'artifacts/packages',
    [string]$RegistrySource,
    [string]$ExpectedPackageDirectory,
    [string]$ScratchRoot,
    [ValidatePattern('^[0-9a-f]{40}$')][string]$ExpectedSourceCommit
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = [IO.Path]::GetFullPath('../../..', $PSScriptRoot)
$packagePath = if ([IO.Path]::IsPathRooted($PackageDirectory)) { $PackageDirectory } else { Join-Path $root $PackageDirectory }
$feed = if ($RegistrySource) { $RegistrySource } else { (Resolve-Path $packagePath).Path }
$version = & (Join-Path $PSScriptRoot 'Get-PackageVersion.ps1')
$cacheVersion = $version.ToLowerInvariant()
$expectedPath = if ($ExpectedPackageDirectory -and [IO.Path]::IsPathRooted($ExpectedPackageDirectory)) { $ExpectedPackageDirectory } elseif ($ExpectedPackageDirectory) { Join-Path $root $ExpectedPackageDirectory } else { $null }
$expectedFeed = if ($expectedPath) { (Resolve-Path $expectedPath).Path } elseif (!$RegistrySource) { $feed } else { $null }
# A fresh cache proves this run consumes these nupkg bytes, not an older local build.
$workParent = if ($ScratchRoot) { $ScratchRoot } else { Join-Path $root 'artifacts' }
$work = Join-Path $workParent "consumer-$SdkMajor-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $work -Force | Out-Null
'<Project />' | Set-Content (Join-Path $work 'Directory.Build.props')
@{sdk = @{version = "$SdkMajor.0.100"; rollForward = 'latestFeature'; allowPrerelease = $false}} | ConvertTo-Json | Set-Content (Join-Path $work 'global.json')
$escapedFeed = [Security.SecurityElement]::Escape($feed)
# Exercise consumers whose feeds allow individual package IDs, including transitive dependencies.
$packageIds = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ReleasePackageIds.txt')
$sourceMappings = ($packageIds | ForEach-Object { "<package pattern=`"$_`" />" }) -join ''
$nugetOrg = 'https://api.nuget.org/v3/index.json'
$publicFeed = $feed.TrimEnd('/') -eq $nugetOrg
if ($publicFeed) {
    "<configuration><packageSources><clear/><add key='nuget.org' value='$nugetOrg'/></packageSources><packageSourceMapping><clear/><packageSource key='nuget.org'><package pattern='*'/></packageSource></packageSourceMapping></configuration>" |
        Set-Content (Join-Path $work 'NuGet.Config')
} else {
@"
<configuration><packageSources><clear /><add key="local" value="$escapedFeed" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources><packageSourceMapping><packageSource key="local">$sourceMappings</packageSource><packageSource key="nuget.org"><package pattern="*" /></packageSource></packageSourceMapping></configuration>
"@ | Set-Content (Join-Path $work 'NuGet.Config')
}
$previousPackages = $env:NUGET_PACKAGES
$env:NUGET_PACKAGES = Join-Path $work 'cache'
Push-Location $work
try {
    $selected = dotnet --version
    if ($selected -notlike "$SdkMajor.*") { throw "Wrong SDK selected: $selected" }
    # Stage the actual template nupkg from the selected feed without adding a runtime reference.
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageDownload Include="ArchPrecept.Templates" Version="[$version]" /></ItemGroup>
</Project>
"@ | Set-Content 'TemplateDownload.csproj'
    dotnet restore 'TemplateDownload.csproj'
    $templatePackage = Join-Path $env:NUGET_PACKAGES "archprecept.templates/$cacheVersion/archprecept.templates.$cacheVersion.nupkg"
    foreach ($mode in @('analyzer-only', 'contracts', 'contracts-only', 'event-sourcing', 'messages', 'publisher', 'host-configuration')) {
        New-Item -ItemType Directory $mode | Out-Null
        $usesAnalyzer = $mode -in @('analyzer-only', 'contracts', 'event-sourcing')
        $directIds = @(switch ($mode) {
            'analyzer-only' { 'ArchPrecept.Analyzers.Core' }
            'contracts' { 'ArchPrecept.Analyzers.Core'; 'ArchPrecept.Contracts.Application' }
            'contracts-only' { 'ArchPrecept.Contracts.Application' }
            'event-sourcing' { 'ArchPrecept.Analyzers.Core'; 'ArchPrecept.Contracts.Domain.EventSourcing' }
            'messages' { 'ArchPrecept.Contracts.Messaging' }
            'publisher' { 'ArchPrecept.Contracts.Application.Messaging' }
        })
        $references = ''
        foreach ($id in $directIds) {
            $privateAssets = if ($id -eq 'ArchPrecept.Analyzers.Core') { ' PrivateAssets="all"' } else { '' }
            $references += "<PackageReference Include=`"$id`" Version=`"$version`"$privateAssets />"
        }
        if ($mode -eq 'host-configuration') {
            $references += '<PackageReference Include="Microsoft.Extensions.Configuration" Version="8.0.0" />'
            Copy-Item -LiteralPath (Join-Path $root 'samples/Messaging/Host/MessagingTransportOptions.cs') -Destination "$mode/MessagingTransportOptions.cs"
        }
        @"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><WarningsAsErrors>CS8032;CS9057;AD0001</WarningsAsErrors></PropertyGroup><ItemGroup>$references</ItemGroup></Project>
"@ | Set-Content "$mode/Consumer.csproj"
        $source = if ($mode -in @('contracts', 'contracts-only')) {
@'
using ArchPrecept.Contracts.Application;
using ArchPrecept.Contracts.Domain;
if (!Result<int>.Success(42).IsSuccess) throw new Exception("Result contract failed");
Console.WriteLine(typeof(IAggregateRoot<>).FullName);
public interface IDerivedDispatcher : IDomainEventDispatcher { }
public sealed class SaveDocumentUseCase(IDomainEventDispatcher dispatcher, IDerivedDispatcher derived)
{
    public Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
}
'@
        } elseif ($mode -eq 'event-sourcing') {
            Get-Content (Join-Path $root 'samples/EventSourcing/Program.cs') -Raw
        } elseif ($mode -eq 'messages') {
            Get-Content (Join-Path $root 'samples/Messaging/Messages.cs') -Raw
        } elseif ($mode -eq 'publisher') {
            Get-Content (Join-Path $root 'samples/Messaging/Publisher.cs') -Raw
        } elseif ($mode -eq 'host-configuration') {
            Get-Content (Join-Path $root 'samples/Messaging/Host/Program.cs') -Raw
        } else { 'Console.WriteLine("Analyzer-only consumer");' }
        $source | Set-Content "$mode/Program.cs"
        dotnet run --project "$mode/Consumer.csproj" -c Release
        $assets = Get-Content "$mode/obj/project.assets.json" -Raw | ConvertFrom-Json
        $installed = @($assets.libraries.PSObject.Properties.Name)
        $expectedIds = @($directIds)
        if ($mode -in @('contracts', 'contracts-only', 'event-sourcing')) { $expectedIds += 'ArchPrecept.Contracts.Domain' }
        if ($mode -eq 'publisher') { $expectedIds += 'ArchPrecept.Contracts.Messaging' }
        $actualArchPrecept = @($installed | Where-Object { $_ -like 'ArchPrecept.*' })
        if ($actualArchPrecept.Count -ne $expectedIds.Count) { throw "Unexpected ArchPrecept dependency set for $mode : $actualArchPrecept" }
        foreach ($id in $expectedIds) {
            if ("$id/$version" -notin $actualArchPrecept) { throw "Missing expected dependency for $mode : $id/$version" }
        }
        if ($mode -ne 'host-configuration' -and ($installed -match '^Microsoft\.Extensions\.Configuration')) { throw "Configuration leaked into contracts for $mode" }
        if (!$usesAnalyzer) { continue }
        # Custom contract must produce the expected rule from the installed analyzer.
        'public interface IRepository<TEntity, TId> { }' | Set-Content "$mode/Violation.cs"
        $PSNativeCommandUseErrorActionPreference = $false
        $diagnostics = dotnet build "$mode/Consumer.csproj" -c Release --no-restore 2>&1 | Out-String
        $code = $LASTEXITCODE
        $PSNativeCommandUseErrorActionPreference = $true
        $diagnostics | Set-Content "$mode/expected-diagnostic.log"
        if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1001' -or $diagnostics -match 'CS8032|CS9057|AD0001') { throw "Analyzer diagnostic smoke failed: $diagnostics" }
        # Actions' pwsh wrapper propagates LASTEXITCODE, including expected negative builds.
        # Clear it only after the diagnostic assertion succeeds; unexpected failures still throw.
        $global:LASTEXITCODE = 0
        if ($mode -eq 'contracts') {
            # No AdditionalFiles, profile selection or Expected declarations. Only the contract changes scope.
            $clockProbe = @'
using ArchPrecept.Contracts.Domain;
public sealed class Parcel : IDomainEntity<int>
{
    public int Id => 1;
    public Parcel(TimeProvider clock) { }
}
public sealed class Offer : IAggregateRoot<int>
{
    public int Id => 2;
    public int Version => 0;
    public Offer(TimeProvider clock) { }
}
public sealed class Plain { public Plain(TimeProvider clock) { } }
'@
            $clockProbe | Set-Content "$mode/Violation.cs"
            $PSNativeCommandUseErrorActionPreference = $false
            $diagnostics = dotnet build "$mode/Consumer.csproj" -c Release --no-restore '-p:ErrorLog=contracts.sarif' 2>&1 | Out-String
            $code = $LASTEXITCODE
            $PSNativeCommandUseErrorActionPreference = $true
            $findings = (Get-Content "$mode/contracts.sarif" -Raw | ConvertFrom-Json).runs[0].results |
                Where-Object { $_.ruleId -eq 'APDDD1030' -and $_.level -eq 'error' }
            $subjects = @($findings | ForEach-Object { $_.properties.customProperties.type } | Sort-Object)
            if ($code -eq 0 -or ($subjects -join ',') -cne 'Offer,Parcel' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') {
                throw "Unexpected clock errors for official contracts: $diagnostics"
            }
            $global:LASTEXITCODE = 0
            $clockProbe.Replace('TimeProvider clock', 'DateTimeOffset at') | Set-Content "$mode/Violation.cs"
            dotnet build "$mode/Consumer.csproj" -c Release --no-restore
            $clockProbe | Set-Content "$mode/Violation.cs"
            '<Project><ItemGroup><AdditionalFiles Include="archprecept.project.xml" /></ItemGroup></Project>' | Set-Content "$mode/Directory.Build.targets"
            '<ArchPrecept version="1"><Rule id="APDDD1030" enabled="false" /></ArchPrecept>' | Set-Content "$mode/archprecept.project.xml"
            dotnet build "$mode/Consumer.csproj" -c Release --no-restore
            @'
using ArchPrecept.Contracts.Application;
public interface IMessageBus { }
public interface IConflictingDispatcher : IDomainEventDispatcher, IMessageBus { }
public sealed class MixedUseCase(IConflictingDispatcher dispatcher)
{
    public Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
}
namespace Other { public interface IDomainEventDispatcher { } }
public sealed class UnrelatedPortUseCase(Other.IDomainEventDispatcher dispatcher)
{
    public Task ExecuteAsync(CancellationToken ct) => Task.CompletedTask;
}
'@ | Set-Content "$mode/Violation.cs"
            $PSNativeCommandUseErrorActionPreference = $false
            $diagnostics = dotnet build "$mode/Consumer.csproj" -c Release --no-restore 2>&1 | Out-String
            $code = $LASTEXITCODE
            $PSNativeCommandUseErrorActionPreference = $true
            if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1016' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Mixed port bypass regression: $diagnostics" }
            if ($diagnostics -notmatch "APDDD1016.*MixedUseCase" -or $diagnostics -notmatch "APDDD1016.*UnrelatedPortUseCase") { throw "Mixed or unrelated same-name port was incorrectly exempted: $diagnostics" }
            $global:LASTEXITCODE = 0
            '<ArchPrecept version="1" profiles="core" namingConventions="false" />' | Set-Content "$mode/archprecept.project.xml"
            $dispatcher = @'
using ArchPrecept.Contracts.Application;
using ArchPrecept.Contracts.Domain;
public class LocalDispatcher : IDomainEventDispatcher
{
    public Task DispatchAsync(IEnumerable<IDomainEvent> events, CancellationToken ct = default) => Task.CompletedTask;
}
'@
            $dispatcher | Set-Content "$mode/Violation.cs"
            $PSNativeCommandUseErrorActionPreference = $false
            $result = dotnet build "$mode/Consumer.csproj" -c Release --no-restore -warnaserror:APDDD1021 2>&1 | Out-String
            $code = $LASTEXITCODE
            $PSNativeCommandUseErrorActionPreference = $true
            if ($code -eq 0 -or $result -notmatch 'error APDDD1021' -or $result -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Missing reference adapter convention: $result" }
            $global:LASTEXITCODE = 0
            $dispatcher.Replace('public class LocalDispatcher', 'public sealed class LocalDispatcher') | Set-Content "$mode/Violation.cs"
            dotnet build "$mode/Consumer.csproj" -c Release --no-restore -warnaserror:APDDD1021
        }
        if ($mode -eq 'event-sourcing') {
            # Core alone selects neither transition nor clock checks. The ES base provides When,
            # while the storage interface only inherits the ordinary aggregate checks.
            '<Project><ItemGroup><AdditionalFiles Include="archprecept.project.xml" /></ItemGroup></Project>' | Set-Content "$mode/Directory.Build.targets"
            '<ArchPrecept version="1" profiles="core" namingConventions="false" />' | Set-Content "$mode/archprecept.project.xml"
            @'
using ArchPrecept.Contracts.Domain;
using ArchPrecept.Contracts.Domain.EventSourcing;
public sealed class InvalidAggregate : EsAggregateRoot<string>
{
    public int State { get; private set; }
    public void ChangeDirectly() { State = 1; }
    protected override void When(IDomainEvent e) { }
}
public sealed class Stored : IESAggregateRoot<int>
{
    public Stored(TimeProvider clock) { }
    public int Id => 1;
    public int Version { get; private set; }
    public IReadOnlyCollection<IDomainEvent> DomainEvents => Array.Empty<IDomainEvent>();
    public void MarkChangesAsCommitted(int committedVersion) => Version = committedVersion;
}
'@ | Set-Content "$mode/Violation.cs"
            $PSNativeCommandUseErrorActionPreference = $false
            $diagnostics = dotnet build "$mode/Consumer.csproj" -c Release --no-restore -warnaserror:APDDD1009 2>&1 | Out-String
            $code = $LASTEXITCODE
            $PSNativeCommandUseErrorActionPreference = $true
            $diagnostics | Set-Content "$mode/expected-es-diagnostic.log"
            if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1009.*InvalidAggregate' -or
                $diagnostics -notmatch 'error APDDD1030.*Stored' -or $diagnostics -match 'APDDD1009.*Stored|CS8032|CS9057|AD0001|error CS\d+') {
                throw "Unexpected EventSourcing contract checks: $diagnostics"
            }
            $global:LASTEXITCODE = 0
        }
    }
    # Exercise exact custom roles and inherited/explicit ports from the installed analyzer without Contracts.
    New-Item -ItemType Directory 'custom-ports' | Out-Null
    @"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><AssemblyName>CustomPorts</AssemblyName><WarningsAsErrors>CS8032;CS9057;AD0001</WarningsAsErrors></PropertyGroup><ItemGroup><PackageReference Include="ArchPrecept.Analyzers.Core" Version="[$version]" PrivateAssets="all" /><AdditionalFiles Include="archprecept.project.xml" /></ItemGroup></Project>
"@ | Set-Content 'custom-ports/Consumer.csproj'
    $customConfiguration = @'
<ArchPrecept version="1" profiles="core,framework" namingConventions="false">
  <Role name="aggregate" metadataName="Custom.IAggregate`1" assembly="CustomPorts" />
  <Role name="aggregate-repository" metadataName="Custom.IWrite`2" assembly="CustomPorts" />
  <Role name="query-repository" metadataName="Custom.IRead" assembly="CustomPorts" />
  <Role name="repository" metadataName="Custom.IStock" assembly="CustomPorts" />
  <Role name="repository" metadataName="Custom.IOrders" assembly="CustomPorts" />
  <Expected type="Custom.IStock" role="repository" />
  <Expected type="Custom.IOrders" role="repository" />
  <Role name="controller" metadataName="Custom.Entry" assembly="CustomPorts" />
  <PureQuery type="Custom.ReadEndpoint" assembly="CustomPorts" enabled="true" />
</ArchPrecept>
'@
    $customConfiguration | Set-Content 'custom-ports/archprecept.project.xml'
    @'
namespace Custom;
public interface IAggregate<TId> { }
public sealed class Customer : IAggregate<string> { }
public sealed class Invoice : IAggregate<int> { }
public interface IWrite<T, TId> where T : IAggregate<TId>
{
    Task<T?> FindByIdAsync(TId id, CancellationToken ct);
    Task SaveAsync(T aggregate, CancellationToken ct);
}
public interface IIntermediate<T> : IWrite<T, string> where T : IAggregate<string> { }
public interface ICustomers : IIntermediate<Customer> { }
public interface IRead { }
public interface IStock { }
public interface IOrders { }
public interface IList : IRead { Task<string[]> ListAsync(); }
public sealed class Store : ICustomers, IWrite<Invoice, int>, IList
{
    Task<Customer?> IWrite<Customer, string>.FindByIdAsync(string id, CancellationToken ct) => Task.FromResult<Customer?>(null);
    Task IWrite<Customer, string>.SaveAsync(Customer aggregate, CancellationToken ct) => Task.CompletedTask;
    Task<Invoice?> IWrite<Invoice, int>.FindByIdAsync(int id, CancellationToken ct) => Task.FromResult<Invoice?>(null);
    Task IWrite<Invoice, int>.SaveAsync(Invoice aggregate, CancellationToken ct) => Task.CompletedTask;
    Task<string[]> IList.ListAsync() => Task.FromResult(Array.Empty<string>());
}
public abstract class Entry { }
public sealed class ReadEndpoint : Entry
{
    public ReadEndpoint(IList reader) { }
}
'@ | Set-Content 'custom-ports/Ports.cs'
    dotnet build 'custom-ports/Consumer.csproj' -c Release
    $customAssets = Get-Content 'custom-ports/obj/project.assets.json' -Raw | ConvertFrom-Json
    if ($customAssets.libraries.PSObject.Properties.Name -match '^ArchPrecept.Contracts\.') { throw 'Custom ports acquired a Contracts dependency.' }
    $customConfiguration.Replace('</ArchPrecept>', '<Role name="repository" metadataName="Custom.IStock" assembly="CustomPorts" /></ArchPrecept>') |
        Set-Content 'custom-ports/archprecept.project.xml'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'custom-ports/Consumer.csproj' -c Release --no-restore -t:Rebuild 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if (!$code -or $diagnostics -notmatch 'error APDDD0001.*Duplicate entry' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') {
        throw "Duplicate repository mapping was not rejected: $diagnostics"
    }
    $global:LASTEXITCODE = 0
    $customConfiguration.Replace('enabled="true"', 'enabled="false"') | Set-Content 'custom-ports/archprecept.project.xml'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'custom-ports/Consumer.csproj' -c Release --no-restore -t:Rebuild 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    $diagnostics | Set-Content 'custom-ports/unselected-query.log'
    if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1014' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Unselected query exception was accepted: $diagnostics" }
    $global:LASTEXITCODE = 0
    $customConfiguration.Replace('</ArchPrecept>', '<PureQuery type="Custom.MixedEndpoint" assembly="CustomPorts" enabled="true" /></ArchPrecept>') | Set-Content 'custom-ports/archprecept.project.xml'
    @'
namespace Custom;
public interface IInvalidCustomers : ICustomers { Task<Customer[]> FindByStatusAsync(string status); }
public class StockStore : IStock { }
public class OrdersStore : IOrders { }
public sealed class MixedEndpoint : Entry
{
    public MixedEndpoint(Store concreteAdapter) { }
}
'@ | Set-Content 'custom-ports/Violations.cs'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'custom-ports/Consumer.csproj' -c Release --no-restore -t:Rebuild '-p:ErrorLog=custom-ports.sarif' 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    $diagnostics | Set-Content 'custom-ports/expected-violations.log'
    if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1001' -or $diagnostics -notmatch 'error APDDD1014' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Custom port negative fixtures failed: $diagnostics" }
    $global:LASTEXITCODE = 0
    $analyzerCache = Join-Path $env:NUGET_PACKAGES "archprecept.analyzers.core/$cacheVersion"
    $analyzerSpec = [xml](Get-Content (Join-Path $analyzerCache 'archprecept.analyzers.core.nuspec') -Raw)
    $packageRevision = $analyzerSpec.package.metadata.repository.commit
    $customSarif = Get-Content 'custom-ports/custom-ports.sarif' -Raw
    $adapters = ($customSarif | ConvertFrom-Json).runs[0].results | Where-Object { $_.ruleId -eq 'APDDD1021' }
    foreach ($type in 'Custom.StockStore', 'Custom.OrdersStore') {
        if (!($adapters | Where-Object { $_.properties.customProperties.type -ceq $type -and $_.properties.customProperties.roleEvidence -eq 'configured-contract' })) {
            throw "Missing APDDD1021 for explicitly mapped repository implementation $type."
        }
    }
    if ($packageRevision -notmatch '^[0-9a-f]{40}$' -or $customSarif -notmatch "blob/$packageRevision/docs/diagnostics/APDDD1001.md") {
        throw 'Installed analyzer HelpLink/SARIF does not identify its packaged source revision.'
    }
    foreach ($relative in @('docs/diagnostics/APDDD1001.md', 'docs/diagnostics/APDDD1014.md', 'docs/product/rule-design-rationale.md', 'rules/catalog.xml')) {
        if (!(Test-Path (Join-Path $analyzerCache $relative))) { throw "Missing version-local rule documentation: $relative" }
    }
    # Use the selected SDK's actual ASP.NET Core reference assemblies, including general MVC scope.
    New-Item -ItemType Directory 'platform-controller' | Out-Null
    @"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework><Nullable>enable</Nullable><WarningsAsErrors>APDDD1004;CS8032;CS9057;AD0001</WarningsAsErrors></PropertyGroup><ItemGroup><FrameworkReference Include="Microsoft.AspNetCore.App" /><PackageReference Include="ArchPrecept.Analyzers.Core" Version="[$version]" PrivateAssets="all" /><AdditionalFiles Include="archprecept.project.xml" /></ItemGroup></Project>
"@ | Set-Content 'platform-controller/Consumer.csproj'
    '<ArchPrecept version="1" profiles="web-api" namingConventions="false" />' | Set-Content 'platform-controller/archprecept.project.xml'
    @'
using Microsoft.AspNetCore.Mvc;
namespace Platform;
[ApiController]
public sealed class DirectController : ControllerBase { }
[ApiController]
public abstract class AttributedBase : ControllerBase { }
public sealed class InheritedController : AttributedBase { }
'@ | Set-Content 'platform-controller/Controllers.cs'
    dotnet build 'platform-controller/Consumer.csproj' -c Release
    @'
namespace Platform
{
    public sealed class MvcController : Microsoft.AspNetCore.Mvc.Controller { }
    [Fake.ApiController]
    public sealed class SameNamedAttributeController : Microsoft.AspNetCore.Mvc.ControllerBase { }
}
namespace Fake
{
    public sealed class ApiControllerAttribute : System.Attribute { }
}
'@ | Set-Content 'platform-controller/Mvc.cs'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'platform-controller/Consumer.csproj' -c Release --no-restore -t:Rebuild 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    $diagnostics | Set-Content 'platform-controller/mvc-and-unrelated-attribute.log'
    if ($code -eq 0 -or $diagnostics -notmatch 'APDDD1004.*MvcController' -or $diagnostics -notmatch 'APDDD1004.*SameNamedAttributeController' -or $diagnostics -match 'APDDD1004.*(?:DirectController|InheritedController)|CS8032|CS9057|AD0001|error CS\d+') {
        throw "Actual ASP.NET Controller/attribute scope regression: $diagnostics"
    }
    $global:LASTEXITCODE = 0
    '[assembly: Microsoft.AspNetCore.Mvc.ApiController]' | Set-Content 'platform-controller/Assembly.cs'
    dotnet build 'platform-controller/Consumer.csproj' -c Release --no-restore -t:Rebuild
    # All rule fixtures share one compiler process per severity/profile, not one project per case.
    New-Item -ItemType Directory 'policy' | Out-Null
    @"
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net$SdkMajor.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><WarningsAsErrors>CS8032;CS9057;AD0001</WarningsAsErrors></PropertyGroup><ItemGroup><PackageReference Include="ArchPrecept.Analyzers.Core" Version="[$version]" PrivateAssets="all" /><AdditionalFiles Include="archprecept.project.xml" /></ItemGroup></Project>
"@ | Set-Content 'policy/Consumer.csproj'
    $policyConfiguration = @'
<ArchPrecept version="1" profiles="legacy,ddd,adapters,delivery,framework">
  <Role name="value-object" metadataName="IValue" assembly="Consumer" />
  <Role name="entity" metadataName="IEntity" assembly="Consumer" />
  <Role name="domain-event-dispatcher" metadataName="ILocalEvents" assembly="Consumer" />
  <Role name="service-locator" metadataName="ServiceLocator" assembly="Consumer" />
  <Role name="outbox-port" metadataName="IAdapterPort" assembly="Consumer" />
  <Role name="db-context" metadataName="DbContext" assembly="Consumer" />
  <Role name="background-service" metadataName="PolicyMatrixWorker" assembly="Consumer" />
  <Expected type="Account" role="entity" />
  <Expected type="Money" role="value-object" />
  <Expected type="MissingExpectedType" role="use-case" />
</ArchPrecept>
'@
    $policyConfiguration | Set-Content 'policy/archprecept.project.xml'
    Get-Content -LiteralPath "$root/tests/dotnet/Consumers/PolicyMatrix.cs.txt", "$root/tests/dotnet/Consumers/AdapterPolicyMatrix.cs.txt", "$root/tests/dotnet/Consumers/DeliveryPolicyMatrix.cs.txt" |
        Set-Content 'policy/Cases.cs'
    dotnet restore 'policy/Consumer.csproj'
    $policyAssets = Get-Content 'policy/obj/project.assets.json' -Raw | ConvertFrom-Json
    if ($policyAssets.libraries.PSObject.Properties.Name -match '^ArchPrecept.Contracts\.') { throw 'Analyzer-only policy consumer gained Contracts runtime dependency.' }
    $installedBindings = Join-Path $analyzerCache 'rules/dotnet/bindings.xml'
    $ruleIds = @(([xml](Get-Content $installedBindings -Raw)).RuleBindings.Binding.diagnostic)
    foreach ($severity in @('error', 'warning', 'none')) {
        (@('root = true', '[*.cs]', 'dotnet_diagnostic.APDDD0002.severity = warning') + @($ruleIds | ForEach-Object { "dotnet_diagnostic.$_.severity = $severity" })) | Set-Content 'policy/.editorconfig'
        $PSNativeCommandUseErrorActionPreference = $false
        $diagnostics = dotnet build 'policy/Consumer.csproj' -c Release --no-restore -t:Rebuild '-p:ErrorLog=policy.sarif' 2>&1 | Out-String
        $code = $LASTEXITCODE
        $PSNativeCommandUseErrorActionPreference = $true
        $diagnostics | Set-Content "policy/$severity.log"
        if ($diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Invalid policy fixture or analyzer load failure: $diagnostics" }
        if ($diagnostics -match 'APDDD101[89].*UnrelatedValueObject') { throw "Unrelated same-name marker acquired an explicit role: $diagnostics" }
        if (($severity -eq 'error') -ne ($code -ne 0)) { throw "Unexpected $severity exit code $code : $diagnostics" }
        foreach ($id in $ruleIds) {
            if ($severity -eq 'none') { if ($diagnostics -match "(?:error|warning) $id") { throw "Disabled rule still reported: $id" } }
            elseif ($diagnostics -notmatch "$severity $id") { throw "Missing $severity diagnostic $id : $diagnostics" }
        }
        $sarif = Get-Content 'policy/policy.sarif' -Raw
        if ($sarif -notmatch 'not-evaluated' -or ($severity -eq 'none' -and $sarif -notmatch 'disabled')) { throw 'Coverage states missing from compiler SARIF.' }
        $global:LASTEXITCODE = 0
    }
    (@('root = true', '[*.cs]', 'dotnet_diagnostic.APDDD0002.severity = warning') + @($ruleIds | ForEach-Object { "dotnet_diagnostic.$_.severity = warning" })) | Set-Content 'policy/.editorconfig'
    # Check each test-project property through MSBuild and the packaged analyzer.
    foreach ($testProperty in @('IsTestProject', 'IsTestingPlatformApplication')) {
        $sarifName = "$testProperty.sarif"
        $diagnostics = dotnet build 'policy/Consumer.csproj' -c Release --no-restore -t:Rebuild "-p:$testProperty=true" "-p:ErrorLog=$sarifName" 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0 -or $diagnostics -notmatch 'warning APDDD1027' -or $diagnostics -match '(?:error|warning) APDDD1028|CS8032|CS9057|AD0001|error CS\d+') { throw "Entity diagnostic regression with $testProperty : $diagnostics" }
        $results = (Get-Content "policy/$sarifName" -Raw | ConvertFrom-Json).runs[0].results
        $initializerScope = $results | Where-Object ruleId -eq 'APDDD0002' | ForEach-Object { $_.properties.customProperties } |
            Where-Object { $_.scopeKind -eq 'type' -and $_.type -eq 'Account' -and $_.diagnosticId -eq 'APDDD1028' }
        if ($initializerScope.status -ne 'not-applicable') { throw "Expected APDDD1028 coverage for Account to be not-applicable with $testProperty." }
    }
    # This analyzer-only consumer uses custom contracts. Core excludes framework, web API, ES and DDD.
    $policyConfiguration.Replace('legacy,ddd,adapters,delivery,framework', 'core') | Set-Content 'policy/archprecept.project.xml'
    $diagnostics = dotnet build 'policy/Consumer.csproj' -c Release --no-restore -t:Rebuild 2>&1 | Out-String
    if ($diagnostics -notmatch 'warning APDDD1002' -or $diagnostics -match 'warning APDDD100[4679]|warning APDDD101[1456789]|warning APDDD102\d|warning APDDD103[0-2]|CS8032|CS9057|AD0001') { throw "Profile selection regression: $diagnostics" }
    # Generated declarations remain excluded, while explicit coverage reports the exclusion.
    $policyConfiguration | Set-Content 'policy/archprecept.project.xml'
    Move-Item -LiteralPath 'policy/Cases.cs' -Destination 'policy/Cases.g.cs'
    $diagnostics = dotnet build 'policy/Consumer.csproj' -c Release --no-restore -t:Rebuild '-p:ErrorLog=generated.sarif' 2>&1 | Out-String
    if ($diagnostics -match '(?:error|warning) APDDD10\d\d|CS8032|CS9057|AD0001') { throw "Generated code exclusion regression: $diagnostics" }
    if ((Get-Content 'policy/generated.sarif' -Raw) -notmatch 'generated declaration is excluded') { throw 'Generated coverage missing.' }
    Move-Item -LiteralPath 'policy/Cases.g.cs' -Destination 'policy/Cases.cs'
    '<ArchPrecept version="1" profiles="typo" />' | Set-Content 'policy/archprecept.project.xml'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'policy/Consumer.csproj' -c Release --no-restore -t:Rebuild 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD0001' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Invalid configuration did not fail distinctly: $diagnostics" }
    $global:LASTEXITCODE = 0

    Copy-Item -LiteralPath (Join-Path $root 'samples/Products') -Destination 'Products' -Recurse
    & (Join-Path $PSScriptRoot 'Test-TemplateConsumer.ps1') -PackageFile $templatePackage -SdkMajor $SdkMajor -ScratchRoot $work -BoundaryTestDirectory (Join-Path $work 'Products/Tests')
    dotnet test 'Products/Tests/Products.Tests.csproj' -c Release "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=net$SdkMajor.0" --logger 'trx;LogFileName=products.trx' --results-directory 'Products/results'
    $productsResults = [xml](Get-Content -LiteralPath 'Products/results/products.trx' -Raw)
    if ('DomainCannotReferenceProductsApi' -cnotin $productsResults.TestRun.TestDefinitions.UnitTest.TestMethod.className) {
        throw 'The generated DomainCannotReferenceProductsApi test should run in the global namespace.'
    }
    # The API derives Product from Domain's AggregateRoot. Forbid that real edge in the disposable copy.
    $reverseTest = 'Products/Tests/ProductsCannotReferenceDomain.cs'
    Copy-Item -LiteralPath 'Products/violations/ProductsCannotReferenceDomain.cs' -Destination $reverseTest
    $PSNativeCommandUseErrorActionPreference = $false
    $failure = dotnet test 'Products/Tests/Products.Tests.csproj' -c Release --no-restore "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=net$SdkMajor.0" --filter 'FullyQualifiedName~Products.Tests.Architecture.ProductsCannotReferenceDomain.' 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if ($code -eq 0 -or $failure -notmatch 'ProductsCannotReferenceDomain: Products\.Api,.* -> ArchPrecept\.Contracts\.Domain,') {
        throw "Expected the selected direct assembly reference to fail its architecture test: $failure"
    }
    $global:LASTEXITCODE = 0
    Remove-Item -LiteralPath $reverseTest
    Copy-Item -LiteralPath 'Products/violations/BadPrice.cs.txt' -Destination 'Products/Api/Violation.cs'
    $PSNativeCommandUseErrorActionPreference = $false
    $diagnostics = dotnet build 'Products/Api/Products.Api.csproj' -c Release --no-restore "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=net$SdkMajor.0" 2>&1 | Out-String
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    if ($code -eq 0 -or $diagnostics -notmatch 'error APDDD1018' -or $diagnostics -notmatch 'error APDDD1019' -or $diagnostics -match 'CS8032|CS9057|AD0001|error CS\d+') { throw "Sample negative fixture failed: $diagnostics" }
    $global:LASTEXITCODE = 0
    Remove-Item -LiteralPath (Join-Path $work 'Products/Api/Violation.cs')
    dotnet build 'Products/Api/Products.Api.csproj' -c Release --no-restore "-p:ArchPreceptVersion=$version" "-p:SampleTargetFramework=net$SdkMajor.0"

    # A missing or incomplete XML file can still yield a successful consumer build.
    $documentedApi = @{
        'ArchPrecept.Analyzers.Core' = @(
            'T:ArchPrecept.Analyzers.Core.RepositoryQueryMethodAnalyzer'
            'M:ArchPrecept.Analyzers.Core.RepositoryQueryMethodAnalyzer.Initialize(Microsoft.CodeAnalysis.Diagnostics.AnalysisContext)'
        )
        'ArchPrecept.Contracts.Domain' = @(
            'T:ArchPrecept.Contracts.Domain.IAggregateRoot`1'
            'P:ArchPrecept.Contracts.Domain.IAggregateRoot`1.Version'
        )
        'ArchPrecept.Contracts.Application' = @(
            'T:ArchPrecept.Contracts.Application.Result`1'
            'M:ArchPrecept.Contracts.Application.Result`1.Success(`0)'
        )
        'ArchPrecept.Contracts.Domain.EventSourcing' = @(
            'T:ArchPrecept.Contracts.Domain.EventSourcing.EsAggregateRoot`1'
            'P:ArchPrecept.Contracts.Domain.EventSourcing.EsAggregateRoot`1.Version'
            'P:ArchPrecept.Contracts.Domain.EventSourcing.EsAggregateRoot`1.DomainEvents'
            'M:ArchPrecept.Contracts.Domain.EventSourcing.EsAggregateRoot`1.MarkChangesAsCommitted(System.Int32)'
        )
        'ArchPrecept.Contracts.Messaging' = @(
            'T:ArchPrecept.Contracts.Messaging.IIntegrationEvent'
            'P:ArchPrecept.Contracts.Messaging.IIntegrationEvent.OccurredOn'
        )
        'ArchPrecept.Contracts.Application.Messaging' = @(
            'T:ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher'
            'M:ArchPrecept.Contracts.Application.Messaging.IIntegrationEventPublisher.PublishAsync(ArchPrecept.Contracts.Messaging.IIntegrationEvent,ArchPrecept.Contracts.Application.Messaging.IntegrationMessageDelivery)'
        )
    }
    foreach ($id in $packageIds) {
        $lowerId = $id.ToLowerInvariant()
        $cacheFolder = Join-Path $env:NUGET_PACKAGES "$lowerId/$cacheVersion"
        if ($ExpectedSourceCommit -or $publicFeed) {
            $spec = ([xml](Get-Content (Join-Path $cacheFolder "$lowerId.nuspec") -Raw)).package.metadata
            if ($spec.id -ne $id -or $spec.version -ne $version) {
                throw "Restored package identity does not match $id/$version."
            }
            if ($ExpectedSourceCommit -and $spec.repository.commit -cne $ExpectedSourceCommit) {
                throw "Restored $id/$version does not identify the tagged source $ExpectedSourceCommit."
            }
        }
        $cached = Join-Path $cacheFolder "$lowerId.$cacheVersion.nupkg"
        if ($expectedFeed -or $publicFeed) {
            $metadata = Get-Content (Join-Path $cacheFolder '.nupkg.metadata') -Raw | ConvertFrom-Json
            if ($metadata.source.TrimEnd('/') -ne $feed.TrimEnd('/')) { throw "Unexpected restore source: $id" }
        }
        if ($publicFeed) {
            # NuGet.org repository-signs the packages returned to consumers.
            dotnet nuget verify $cached --all
        }
        if ($expectedFeed) {
            $expected = Join-Path $expectedFeed "$id.$version.nupkg"
            if ($publicFeed) {
                $unsignedHash = (Get-FileHash $expected -Algorithm SHA512).Hash
                if ($metadata.contentHash -cne [Convert]::ToBase64String([Convert]::FromHexString($unsignedHash))) {
                    throw "Restored package content differs from the unsigned release artifact: $id"
                }
            } elseif ((Get-FileHash $cached -Algorithm SHA256).Hash -ne (Get-FileHash $expected -Algorithm SHA256).Hash) {
                throw "Restored bytes differ from tested artifact: $id"
            }
        }
        if ($documentedApi.ContainsKey($id)) {
            $assetDirectory = if ($id -eq 'ArchPrecept.Analyzers.Core') { 'analyzers/dotnet/cs' } else { 'lib/net8.0' }
            $documentationPath = Join-Path $cacheFolder "$assetDirectory/$id.xml"
            $documentation = [xml](Get-Content -LiteralPath $documentationPath -Raw)
            if ($documentation.doc.assembly.name -cne $id) {
                throw "Restored API XML assembly name does not match $id in $documentationPath"
            }
            foreach ($memberId in $documentedApi[$id]) {
                $summary = $documentation.SelectSingleNode("/doc/members/member[@name='$memberId']/summary")
                if ([string]::IsNullOrWhiteSpace($summary.InnerText)) {
                    throw "Restored API XML is missing a summary for $memberId in $documentationPath"
                }
            }
            Write-Host "Restored API XML contains type and member documentation: $id ($assetDirectory/$id.xml)"
        }
    }
    if ($ExpectedSourceCommit) {
        Write-Host "All $($packageIds.Count) restored packages identify source commit $ExpectedSourceCommit."
    }
    if ($publicFeed) {
        Write-Host "All $($packageIds.Count) restored NuGet.org packages passed signature and restore-source verification."
    }
    if ($expectedFeed) {
        Write-Host "All $($packageIds.Count) restored nupkg hashes and cache sources match the tested artifact and selected feed."
    }
    Write-Host "Package consumers passed on SDK $selected (net$SdkMajor.0): reference and custom templates, seven adoption modes, $($ruleIds.Count) rules with severity overrides, assembly coverage, layered consumers, and Products HTTP/use-case tests and repair."
} finally {
    Pop-Location
    $env:NUGET_PACKAGES = $previousPackages
}
