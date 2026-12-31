// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.PlatformServices;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// What a compile starts from: its contract, entry, exports, roots, settings and world.
public sealed class CompilationPreparationBuilderTests
{
    private static readonly MethodDefinitionModel Main = ValidationTestData.Method();
    private static readonly EntityKey ArgumentFactory = Key(0x06000021);
    private static readonly EntityKey Exit = Key(0x06000022);
    private static readonly EntityKey StackTrace = Key(0x06000023);
    private static readonly ComponentBoundaryContract World = new("test:app", "app",
        [new CanonicalAbiFunction("test:app/host", "ping", Key(0x06000030), [], null)], []);

    private readonly StageCapabilities _capabilities = new();
    private ComponentBoundaryContract _contract = ComponentBoundaryContract.Empty;
    private MethodDefinitionModel? _entryPoint = Main;

    // An executable's argument factory and exit are kept as methods its entry calls.
    [Fact]
    public void AnExecutablesArgumentsAndExitAreRoots()
    {
        var options = EmissionFixtures.Options with { InliningExcludedMethods = [Key(0x06000040)], ClosureOrderSeed = 3 };

        var prepared = Prepare(options);

        Assert.Equal((ArgumentFactory, Exit), (prepared.EntryPointArgumentFactory, prepared.EntryPointExit));
        Assert.Equal([StackTrace, ArgumentFactory, Exit], prepared.ReachabilityRoots.Methods);
        Assert.Empty(prepared.ReachabilityRoots.InvokedMethods);
        Assert.Same(options, prepared.Options);
        Assert.Equal(options.InliningExcludedMethods, prepared.InliningExcludedMethods);
        Assert.Equal(3, prepared.ClosureOrderSeed);
        Assert.Null(prepared.ReceiverFlowAuditFailure);
        Assert.False(prepared.ReportsReceiverFlow);
    }

    [Fact]
    public void ALibraryHasNoArgumentsOrExit()
    {
        _entryPoint = null;

        var prepared = Prepare(EmissionFixtures.Options);

        Assert.Null(prepared.EntryPointArgumentFactory);
        Assert.Null(prepared.EntryPointExit);
        Assert.Equal([StackTrace], prepared.ReachabilityRoots.Methods);
    }

    // A callback named for native code is entered from outside, so it is an invoked root; one without a name is
    // reached only where the program takes its address.
    [Fact]
    public void NamedNativeCallbacksAreInvokedRoots()
    {
        var named = Main with { Key = Key(0x06000050), NativeCallback = new([], "tick", false, false) };
        var unnamed = Main with { Key = Key(0x06000051), NativeCallback = new([], null, false, false) };

        var prepared = Prepare(EmissionFixtures.Options,
            new MetadataCompilationSnapshot([], EmissionFixtures.App, [], [named, unnamed, Main], []));

        Assert.Equal([named.Key], prepared.ReachabilityRoots.InvokedMethods);
    }

    [Fact]
    public void AReceiverFlowAuditFailsThroughCoreLibsMethod()
    {
        var prepared = Prepare(EmissionFixtures.Options with { ReceiverFlowAudit = true });

        Assert.Equal(Audit.Key, prepared.ReceiverFlowAuditFailure);
        Assert.Equal([Audit.Key], prepared.ReachabilityRoots.InvokedMethods);
        Assert.True(prepared.ReportsReceiverFlow);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AValueSetAuditIsAskedFor(bool audits) =>
        Assert.Equal(audits, Prepare(EmissionFixtures.Options with { ValueSetAudit = audits }).AuditsValueSets);

    [Theory]
    [InlineData("trace.json", LogLevel.Debug, true)]
    [InlineData(null, LogLevel.Trace, true)]
    [InlineData(null, LogLevel.Debug, false)]
    public void ReceiverFlowIsReportedToATraceOrATraceLog(string? tracePath, LogLevel level, bool reports) =>
        Assert.Equal(reports, Prepare(EmissionFixtures.Options with { DiagnosticTracePath = tracePath, DiagnosticLogLevel = level }).ReportsReceiverFlow);

    // A JavaScript host runs a build with the JavaScript export boundary, and one without a WIT world.
    [Theory]
    [InlineData(false, null, true, false)]
    [InlineData(false, "world.wit", false, false)]
    [InlineData(true, "world.wit", true, true)]
    public void TheWorldKnowsItsHost(bool exportBoundary, string? wit, bool javaScriptHost, bool hostEventLoop)
    {
        var prepared = Prepare(EmissionFixtures.Options with { UseJavaScriptExportBoundary = exportBoundary, WitPath = wit });

        Assert.Equal(javaScriptHost, prepared.World.JavaScriptHost);
        Assert.Equal(hostEventLoop, prepared.World.HostEventLoop);
        Assert.Equal(javaScriptHost, _capabilities.ArgumentsOf<IDeclinedJavaScriptBindingReporter>()[^1]);
        Assert.Equal(prepared.World.Wasi, _capabilities.ArgumentsOf<IPlatformServiceBindingResolver>()[^1]);
    }

    // Only a JavaScript host can give a program its symbols files.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void TheWorldKnowsWhetherItsHostGivesSymbols(bool exportBoundary, bool gives, bool expected) =>
        Assert.Equal(expected, Prepare(EmissionFixtures.Options with
        {
            UseJavaScriptExportBoundary = exportBoundary,
            HostGivesSymbols = gives,
        }).World.HostGivesSymbols);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWorldKnowsABarebonesProgram(bool barebones) =>
        Assert.Equal(barebones, Prepare(EmissionFixtures.Options with { Barebones = barebones }).World.Barebones);

    // CoreLib's own switches follow the compile's options; the program's others stay as it set them.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CoreLibsSwitchesFollowTheOptions(bool on)
    {
        var options = EmissionFixtures.Options with
        {
            EmitTypeNames = on,
            Collector = on ? RuntimeCollector.NetWasmGen : null,
            CodeSplitting = on,
            FeatureSwitches = EmissionFixtures.Options.FeatureSwitches.SetItem("App.Feature", true),
        };

        var prepared = Prepare(options);

        Assert.Equal(on, prepared.World.FeatureSwitches["NetWasm.Runtime.TypeNames"]);
        Assert.Equal(on, prepared.World.FeatureSwitches["NetWasm.Runtime.Generations"]);
        Assert.Equal(on, prepared.World.FeatureSwitches[CodeSplittingPartitioner.FeatureSwitch]);
        Assert.True(prepared.World.FeatureSwitches["App.Feature"]);
        Assert.Equal(on, prepared.ProvesYoungConstructors);
    }

    // A barebones module imports only what the program declares, so it has none of a host's services either.
    [Fact]
    public void ABarebonesModuleHasNoHostServices()
    {
        _entryPoint = null;

        var world = Prepare(EmissionFixtures.Options with { Barebones = true, EntryPointKind = CompilerEntryPointKind.Library }).World;

        Assert.False(world.EventLoop || world.MonotonicClock || world.ProcessExit || world.HostEventLoop || world.Wasi);
    }

    // A framework library's messages are always decided: full text, as .NET shows them, unless the project asks for keys.
    [Theory]
    [InlineData(null, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void MessagesAreFullTextUnlessTheProjectAsksForKeys(bool? project, bool usesKeys)
    {
        const string ResourceKeys = "System.Resources.UseSystemResourceKeys";
        var options = EmissionFixtures.Options;
        if (project is { } value)
            options = options with { FeatureSwitches = options.FeatureSwitches.SetItem(ResourceKeys, value) };

        Assert.Equal(usesKeys, Prepare(options).World.FeatureSwitches[ResourceKeys]);
    }

    // A plain core module imports only what its world declares, so CoreLib gets none of a host's services.
    [Fact]
    public void APlainCoreModuleHasNoHostServices()
    {
        _contract = World;
        _entryPoint = null;

        var world = Prepare(EmissionFixtures.Options with
        {
            PlainCoreModule = true,
            EntryPointKind = CompilerEntryPointKind.Library,
            UseJavaScriptExportBoundary = true,
            HostGivesSymbols = true,
        }).World;

        Assert.False(world.EventLoop || world.MonotonicClock || world.ProcessExit || world.HostEventLoop || world.HostGivesSymbols || world.Wasi);
    }

    [Theory]
    [InlineData(false, CompilerEntryPointKind.Library)]
    [InlineData(true, CompilerEntryPointKind.ManagedExecutable)]
    public void APlainCoreModuleIsALibraryOfAWorld(bool hasWorld, CompilerEntryPointKind kind)
    {
        if (hasWorld) _contract = World;

        var failure = Assert.Throws<CompilerException>(() =>
            Prepare(EmissionFixtures.Options with { PlainCoreModule = true, EntryPointKind = kind }));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
    }

    [Fact]
    public void NeedsAProgramAndOptions()
    {
        Assert.Throws<ArgumentNullException>(() => Builder().Prepare(null!, EmissionFixtures.Options));
        Assert.Throws<ArgumentNullException>(() => Builder().Prepare(EmissionFixtures.Snapshot, null!));
    }

    private static MethodDefinitionModel Audit { get; } = Main with { Key = Key(0x06000060), Name = "Fail" };

    private static EntityKey Key(int token) => new(EmissionFixtures.App, token);

    private CompilationPreparation Prepare(CompilerOptions options, MetadataCompilationSnapshot? metadata = null) =>
        Builder().Prepare(metadata ?? EmissionFixtures.Snapshot, options);

    private CompilationPreparationBuilder Builder()
    {
        var auditType = ValidationTestData.Type() with { Methods = [Audit.Key] };
        var exports = ImmutableArray.Create(new ProgramExport("run", Main.Key));
        return new(
            Creates<IBaseTypeResolverFactory, IBaseTypeResolver>(),
            Creates<IJavaScriptAsyncBindingResolverFactory, IJavaScriptAsyncBindingResolver>(),
            _capabilities.Of<IComponentContractResolver>(_contract),
            _capabilities.Of<IInteropDeclarationValidator>(),
            _capabilities.Of<ICompilationEntryResolver>(new CompilationEntry(_entryPoint, exports)),
            _capabilities.Of<IComponentExportMerger>(exports),
            _capabilities.Of<ITypeFinderFactory>(_capabilities.Of<ITypeFinder>(auditType)),
            Creates<ITypeDefinitionResolverFactory, ITypeDefinitionResolver>(),
            Creates<ITypeIdentityResolverFactory, ITypeIdentityResolver>(),
            Creates<IBaseTypeIdentityResolverFactory, IBaseTypeIdentityResolver>(),
            Creates<IFieldRepositoryFactory, IFieldRepository>(),
            _capabilities.Of<IMethodRepositoryFactory>(_capabilities.Of<IMethodRepository>(Audit)),
            Creates<IMethodInstanceResolverFactory, IMethodInstanceResolver>(),
            Creates<IMethodFinderFactory, IMethodFinder>(),
            Creates<ISymbolFormatterFactory, ISymbolFormatter>(),
            _capabilities.Of<IStackTraceReachabilityRootProvider>(ReachabilityRoots.Empty with { Methods = [StackTrace] }),
            _capabilities.Of<IManagedExecutableArgumentFactoryResolver>(ArgumentFactory),
            Creates<IMethodBodyReaderFactory, IMethodBodyReader>(),
            _capabilities.Of<IManagedExecutableExitResolver>(Exit),
            _capabilities.Of<IWasmOptimizationSettingsResolver>(EmissionFixtures.Settings()),
            Creates<IPlatformServiceBindingResolverFactory, IPlatformServiceBindingResolver>(),
            _capabilities.Of<IDeclinedJavaScriptBindingReporter>());
    }

    private TFactory Creates<TFactory, TCreated>()
        where TFactory : class
        where TCreated : class => _capabilities.Of<TFactory>(_capabilities.Of<TCreated>());
}
