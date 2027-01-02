// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class WasmModuleEmitterContractTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, 0)]
    [InlineData(WasmTarget.Wasm64, 0)]
    [InlineData(WasmTarget.Wasm32, 1)]
    [InlineData(WasmTarget.Wasm64, 1)]
    [InlineData(WasmTarget.Wasm32, 2)]
    [InlineData(WasmTarget.Wasm64, 2)]
    [InlineData(WasmTarget.Wasm32, 3)]
    [InlineData(WasmTarget.Wasm64, 3)]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 4)]
    [InlineData(WasmTarget.Wasm32, 5)]
    [InlineData(WasmTarget.Wasm64, 5)]
    [InlineData(WasmTarget.Wasm32, 6)]
    [InlineData(WasmTarget.Wasm64, 6)]
    [InlineData(WasmTarget.Wasm32, 7)]
    [InlineData(WasmTarget.Wasm64, 7)]
    [InlineData(WasmTarget.Wasm32, 8)]
    [InlineData(WasmTarget.Wasm64, 8)]
    [InlineData(WasmTarget.Wasm32, 9)]
    [InlineData(WasmTarget.Wasm64, 9)]
    [InlineData(WasmTarget.Wasm32, 10)]
    [InlineData(WasmTarget.Wasm64, 10)]
    [InlineData(WasmTarget.Wasm32, 11)]
    [InlineData(WasmTarget.Wasm64, 11)]
    [InlineData(WasmTarget.Wasm32, 12)]
    [InlineData(WasmTarget.Wasm64, 12)]
    public void PublishesOnlyTheSelectedOptionalRuntimeFeature(WasmTarget width, int feature)
    {
        var fixture = new Fixture(width, false, ephemerons: feature == 0,
            weakHandles: feature == 1, diagnostics: feature == 2, randomSeed: feature == 3, objectClone: feature == 4,
            objectGeneration: feature == 5, youngCollection: feature == 6, typeExtension: feature == 7, stackTraceRenaming: feature == 8,
            dispatchMissReport: feature == 9, unhandledExceptionHint: feature == 10, unobservedTaskReport: feature == 11,
            stackTrace: feature == 12);
        var expected = feature switch
        {
            0 => NetWasmRuntimeFeatureIds.EphemeronHandles,
            1 => NetWasmRuntimeFeatureIds.WeakHandles,
            // The runtime's hash seed, and its wasi:random import, only where a hash is seeded.
            3 => NetWasmRuntimeFeatureIds.RandomSeed,
            // MemberwiseClone's runtime copy, only where an object is cloned.
            4 => NetWasmRuntimeFeatureIds.ObjectClone,
            // What GC.GetGeneration and GC.Collect(0) ask of a collector with generations.
            5 => NetWasmRuntimeFeatureIds.ObjectGeneration,
            6 => NetWasmRuntimeFeatureIds.YoungCollection,
            // What a hot-reload build's patches tell the runtime.
            7 => NetWasmRuntimeFeatureIds.TypeExtension,
            8 => NetWasmRuntimeFeatureIds.StackTraceRenaming,
            // The runtime's own lines on standard error, only where the program can cause what they report.
            9 => NetWasmRuntimeFeatureIds.DispatchMissReport,
            10 => NetWasmRuntimeFeatureIds.UnhandledExceptionReport,
            11 => NetWasmRuntimeFeatureIds.UnobservedTaskReport,
            // The runtime's stack-trace recorder, only where the program records stack traces.
            12 => NetWasmRuntimeFeatureIds.StackTrace,
            _ => NetWasmRuntimeFeatureIds.StructuredCommandDiagnostics,
        };

        fixture.Emitter.Emit(fixture.Target);

        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        Assert.Equal(new[] { "feature", expected }.Order(StringComparer.Ordinal), built.RuntimeFeatures);
    }

    // The accesses are checked after the last pass that writes code, by the import the module selected.
    [Fact]
    public void TheCheckedModeChecksTheAccessesOfTheFinishedFunctions()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, initializes: false);
        var plan = fixture.Target.Plan with
        {
            RuntimeImportSelection = fixture.Target.Plan.RuntimeImportSelection with { IncludeCheckedAccess = true },
        };
        var target = fixture.Target with
        {
            Request = fixture.Target.Request with { CheckAccesses = true, FoldImplicitThrows = true },
            Plan = plan,
        };

        fixture.Emitter.Emit(target);

        var calls = fixture.Calls.Select(call => call.Capability).ToList();
        Assert.Equal(calls.IndexOf("implicitThrows") + 1, calls.IndexOf("checkedAccesses"));
        var arguments = fixture.Arguments("checkedAccesses");
        Assert.Same(fixture.Arguments("implicitThrows")[0], arguments[0]);
        Assert.Equal(fixture.Imports.Length, arguments[1]);
        Assert.Equal(WasmRuntimeImports.CreateCatalog().Resolve(RuntimeImportSymbol.CheckedAccess, plan.RuntimeImportSelection), arguments[2]);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void EmitPreservesNativeFactsAndRequestOwnedPlansAcrossEveryCapability(WasmTarget width, bool initializes)
    {
        var fixture = new Fixture(width, initializes);
        var emitter = Assert.IsAssignableFrom<IWasmModuleEmitter>(fixture.Emitter);

        var result = emitter.Emit(fixture.Target);

        Assert.Same(fixture.Result, result);
        Assert.Equal(Fixture.SuccessOrder, fixture.Calls.Select(call => call.Capability).ToArray());
        var imports = Assert.IsType<ModuleImportCollectionRequest>(fixture.Arguments("imports")[0]);
        Assert.Same(fixture.Target.Request, imports.Emission);
        Assert.Same(fixture.Target.Plan.NativeImports, imports.NativeImports);
        Assert.Equal(width, imports.Target);
        Assert.Same(fixture.Target.HostCallbacks, imports.HostCallbacks);
        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        Assert.Same(fixture.Target.Plan.NativeImports, built.NativeImports);
        Assert.Same(fixture.Target.Plan.NativeCallbacks, built.NativeCallbacks);
        Assert.Equal(96, built.StaticDataEnd);
        Assert.Equal(fixture.Imports.ToArray(), built.Module.FunctionImports.ToArray());
        Assert.Equal(width, built.Module.Target);
        Assert.Equal(!initializes, built.Module.IncludeNameSection);
        Assert.Equal(["feature"], built.RuntimeFeatures.ToArray());
        Assert.Equal(Fixture.KeptTargetTypes, built.Module.CallTypes);
        Assert.Equal(Fixture.KeptTargetTypes, Assert.IsType<DelegateInvokeTarget>(fixture.Arguments("delegates")[2]).KeptTargetTypes.Types.Select(static type => type.Type));
        Assert.Equal(fixture.Target.Plan.StackTraceMethods.Symbols.ToArray(), built.StackTraceSymbols.ToArray());
        var runtime = fixture.Arguments("runtime");
        Assert.Equal(fixture.Imports.Length, Assert.IsType<int>(runtime[1]));
        Assert.Same(fixture.Target.Request.EntryPoint, runtime[4]);
        var initialization = Assert.IsType<RuntimeInitializationPlan>(runtime[5]);
        Assert.Equal(96, initialization.StaticDataEnd);
        Assert.Equal(initializes ? [new ModuleInitializerCall(80, 91)] : [], initialization.ModuleInitializers.ToArray());
        // Every entry and the component boundary get the plan that names the appended initializers.
        var initializer = fixture.Arguments("runtimeInitializer");
        Assert.Equal(fixture.Imports.Length, Assert.IsType<int>(initializer[1]));
        Assert.Equal(initialization with { InitializerFunctionIndex = null, StateInitializerFunctionIndex = null },
            Assert.IsType<RuntimeInitializationPlan>(initializer[2]));
        Assert.Equal(30, initialization.InitializerFunctionIndex);
        Assert.Equal(29, initialization.StateInitializerFunctionIndex);
        Assert.Same(initialization, fixture.Arguments("callbacks")[5]);
        Assert.Same(initialization, fixture.Arguments("requested")[6]);
        Assert.Same(initialization, fixture.Arguments("component")[5]);
        Assert.Equal(width, Assert.IsType<WasmTarget>(fixture.Arguments("component")[4]));
        Assert.Same(fixture.Target.Instructions, fixture.Arguments("managed")[6]);
        Assert.Same(fixture.Target.Instructions, fixture.Arguments("constructed")[7]);
        Assert.Same(fixture.Target.Instructions, fixture.Arguments("filters")[5]);
        Assert.Equal(21, fixture.Arguments("exports")[1]);
        Assert.Equal(22, fixture.Arguments("exports")[2]);
        Assert.Equal(23, fixture.Arguments("exports")[3]);
        Assert.Same(built.Module.Functions, fixture.Arguments("boundary")[0]);
        Assert.Equal(fixture.Exports, built.Module.Exports.ToArray());
    }

    [Theory]
    [InlineData("imports")]
    [InlineData("boundary")]
    [InlineData("result")]
    public void EmitPropagatesCapabilityFailureWithoutInvokingLaterCapabilities(string stage)
    {
        var fixture = new Fixture(WasmTarget.Wasm32, false) { FailureAt = stage };
        var emitter = Assert.IsAssignableFrom<IWasmModuleEmitter>(fixture.Emitter);

        var failure = Assert.Throws<InvalidOperationException>(() => emitter.Emit(fixture.Target));

        Assert.Same(fixture.Failure, failure);
        var expected = Fixture.SuccessOrder.Take(Array.IndexOf(Fixture.SuccessOrder, stage) + 1);
        Assert.Equal(expected, fixture.Calls.Select(call => call.Capability));
    }

    [Fact]
    public void EmitRejectsAnAbsentTargetBeforeInvokingCapabilities()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, false);
        var emitter = Assert.IsAssignableFrom<IWasmModuleEmitter>(fixture.Emitter);

        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!));

        Assert.Empty(fixture.Calls);
    }

    // The outlined regions' functions follow all others, so they come before the exports and boundary are checked.
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void EmitOutlinesOnlyWhereTheRequestAsksAndASelectorIsFound(bool? selectorFound)
    {
        var fixture = new Fixture(WasmTarget.Wasm32, false, outlines: selectorFound);

        fixture.Emitter.Emit(fixture.Target);

        var order = fixture.Calls.Select(call => call.Capability).ToArray();
        if (selectorFound is not true)
        {
            Assert.Equal(Fixture.SuccessOrder, order);
            return;
        }
        Assert.Equal(Fixture.SuccessOrder, order.Where(capability => capability != "outliner"));
        Assert.Equal(Array.IndexOf(order, "exportValidation") - 1, Array.IndexOf(order, "outliner"));
        var outlined = fixture.Arguments("outliner");
        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        Assert.Same(built.Module.Functions, outlined[0]);
        Assert.Equal(fixture.Imports.Length, Assert.IsType<int>(outlined[1]));
        Assert.Same(fixture.Selector, outlined[2]);
    }

    [Fact]
    public void EmitPublishesSelectedFinalizationRuntimeFeature()
    {
        var fixture = new Fixture(
            WasmTarget.Wasm32,
            initializes: false,
            finalization: true);

        fixture.Emitter.Emit(fixture.Target);

        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(
            fixture.Arguments("result")[0]);
        Assert.Equal(
            ["feature", NetWasmRuntimeFeatureIds.Finalization],
            built.RuntimeFeatures.ToArray());
    }

    // A hot-reload build with stack traces records them and names them again; the runtime pack reads the list in order.
    [Fact]
    public void EmitPublishesTheStackTraceFeaturesInOrder()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, initializes: false, stackTraceRenaming: true, stackTrace: true);

        fixture.Emitter.Emit(fixture.Target);

        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        Assert.Equal(
            ["feature", NetWasmRuntimeFeatureIds.StackTrace, NetWasmRuntimeFeatureIds.StackTraceRenaming],
            built.RuntimeFeatures.ToArray());
    }

    [Fact]
    public void EmitPublishesTheStartupSnapshotRuntimeFeature()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, initializes: false, startupSnapshot: true);

        fixture.Emitter.Emit(fixture.Target);

        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        Assert.Equal(["feature", NetWasmRuntimeFeatureIds.StartupSnapshot], built.RuntimeFeatures.ToArray());
    }

    // The link leaves out what no function of the module calls; an edit of the running program may be the first to call it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModuleThatTakesEditsKeepsTheImportsNothingCalls(bool takesEdits)
    {
        var type = WasmFunctionType.Create(CliValueKind.Void);
        ImmutableArray<WasmFunctionImport> imports =
        [
            new(RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeInitialize, type),
            new(RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeValueFrameEnter, type),
            new(RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeHandleNew, type),
        ];
        var fixture = new Fixture(WasmTarget.Wasm32, initializes: false, imports: imports);

        fixture.Emitter.Emit(fixture.Target with
        {
            Request = fixture.Target.Request with { PatchReserve = takesEdits ? PatchReserve.HotReload : PatchReserve.None },
        });

        var built = Assert.IsType<WasmModuleEmissionBuildRequest>(fixture.Arguments("result")[0]);
        ImmutableArray<WasmFunctionImport> kept = takesEdits ? imports : [imports[0], imports[0], imports[0]];
        ImmutableArray<string> features = takesEdits
            ? ["feature", NetWasmRuntimeFeatureIds.StrongHandles, NetWasmRuntimeFeatureIds.ValueFrames]
            : ["feature"];
        Assert.Equal(kept, built.Module.FunctionImports);
        Assert.Equal(features, built.RuntimeFeatures);
        // Only code and exports are searched for a use, so nothing else in the module may name a function.
        Assert.Null(built.Module.Table);
        Assert.Null(built.Module.SharedStorage);
        Assert.Null(built.Module.DefinedMemory);
        Assert.Null(built.Module.StartFunction);
    }

    [Fact]
    public void EmitRejectsNamedCallbackCollidingWithAComponentExport()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, false)
        {
            NativeCallbackExportName = "initialize",
            ComponentExportName = "initialize",
        };
        var emitter = Assert.IsAssignableFrom<IWasmModuleEmitter>(fixture.Emitter);

        var exception = Assert.Throws<CompilerException>(() => emitter.Emit(fixture.Target));

        Assert.Equal(DiagnosticCode.NativeInterop, exception.Diagnostic.Code);
        Assert.Equal(
            Fixture.SuccessOrder.TakeWhile(capability => capability != "boundary"),
            fixture.Calls.Select(call => call.Capability));
    }

    private sealed class Fixture
    {
        public static ImmutableArray<WasmFunctionType> KeptTargetTypes { get; } = [WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I8)];

        public static readonly string[] SuccessOrder =
        [
            "entry", "indices", "keptDelegateTargets", "imports", "managed", "constructed", "managedThrow", "ruledOutThrow",
            "delegates", "sharedDispatches", "jsImportForwarders", "static",
            "nativeCallbacks", "runtimeInitializer", "callbacks", "async", "filters", "runtime", "requested", "exports", "snapshotExport", "component", "exportValidation", "boundary", "result",
        ];

        public Fixture(
            WasmTarget width,
            bool initializes,
            bool finalization = false,
            bool ephemerons = false,
            bool weakHandles = false,
            bool diagnostics = false,
            bool randomSeed = false,
            bool objectClone = false,
            bool objectGeneration = false,
            bool youngCollection = false,
            bool? outlines = null,
            bool startupSnapshot = false,
            bool typeExtension = false,
            bool stackTraceRenaming = false,
            bool dispatchMissReport = false,
            bool unhandledExceptionHint = false,
            bool unobservedTaskReport = false,
            bool stackTrace = false,
            ImmutableArray<WasmFunctionImport>? imports = null)
        {
            if (imports is { } given) Imports = given;
            var (request, plan) = WasmModulePlanInvariantValidatorTests.CreateNativePlan();
            plan = plan with
            {
                RuntimeImportSelection = plan.RuntimeImportSelection with
                {
                    IncludeFinalization = finalization,
                    IncludeEphemeronHandles = ephemerons,
                    IncludeWeakHandles = weakHandles,
                    IncludeRandomSeed = randomSeed,
                    IncludeObjectClone = objectClone,
                    IncludeStartupSnapshot = startupSnapshot,
                    IncludeObjectGeneration = objectGeneration,
                    IncludeYoungCollection = youngCollection,
                    IncludeTypeExtension = typeExtension,
                    IncludeStackTraceRenaming = stackTraceRenaming,
                    IncludeDispatchMissReport = dispatchMissReport,
                    IncludeUnhandledExceptionHint = unhandledExceptionHint,
                    IncludeUnobservedTaskReport = unobservedTaskReport,
                    IncludeStackTrace = stackTrace,
                },
            };
            request = request with { StructuredDiagnostics = diagnostics, OutlineSuspendPaths = outlines is not null };
            var data = ModuleDataPlan.Empty with { StaticDataEnd = 96 };
            if (initializes)
            {
                request = request with { ModuleInitializers = [EmitterTestSupport.EntryKey], EmitStackTrace = true };
                data = data with
                {
                    StaticInitializerGuards = ImmutableDictionary.CreateRange(data.StaticInitializerGuards).Add(
                        StaticInitializerGuard.KeyFor(EmitterTestSupport.EntryKey),
                        new(80, EmitterTestSupport.EntryKey, null) { FunctionIndex = OptionalFunctionIndex.At(91) }),
                };
            }
            Target = new(request, plan, data, []);
            var program = new FakeProgram();
            Emitter = new WasmModuleEmitter(program, program,
                new RecordingLayoutProvider(width == WasmTarget.Wasm64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32),
                Capability<IManagedDefinitionSetAppender>("managed"),
                Capability<IConstructedMethodSetAppender>("constructed"),
                Capability<IManagedThrowFunctionAppender>("managedThrow"),
                Capability<IRuledOutThrowFunctionAppender>("ruledOutThrow"),
                Capability<IDelegateFunctionAppender>("delegates"),
                Capability<IKeptDelegateTargetTypeReader>("keptDelegateTargets", KeptTargetTypes),
                Capability<ISharedVirtualDispatchFunctionAppender>("sharedDispatches"),
                Capability<IJSImportForwarderFunctionAppender>("jsImportForwarders"),
                Capability<INativeCallbackFunctionAppender>("nativeCallbacks"),
                Capability<IHostCallbackSetAppender>("callbacks"),
                Capability<IAsyncJSImportSetAppender>("async"),
                Capability<IFilterFunctionSetAppender>("filters"),
                Capability<IRuntimeFunctionAppender>("runtime", new RuntimeFunctionAppendResult(22, 23, 21)),
                new NoStartupPreflights(),
                Capability<IRequestedExportSetAppender>("requested"),
                Capability<IComponentFunctionAppender>("component", ImmutableArray.Create("feature")),
                Capability<IFunctionIndexResolverFactory>("indices", Capability<IFunctionIndexResolver>("resolve")),
                Capability<IModuleExportCollector>("exports", Exports),
                Capability<IModuleExportValidator>("exportValidation"),
                Capability<IModuleImportCollector>("imports", Imports),
                Capability<IEntryPointValidator>("entry"),
                Capability<IManagedBoundaryPlanValidator>("boundary"),
                Capability<IWasmModuleEmissionResultBuilder>("result", Result),
                Capability<IStaticInitializerFunctionAppender>("static"),
                Capability<IRuntimeInitializerFunctionAppender>("runtimeInitializer", AppendedInitializers),
                Capability<IStartupSnapshotExportAppender>("snapshotExport"),
                new NetWasm.Compiler.Wasm.Units.CompiledUnitSymbolBinder(
                    new NetWasm.Compiler.Wasm.Units.CompiledUnitState(null),
                    new NetWasm.Compiler.Wasm.Units.WasmFunctionSymbolBuilder()),
                new NetWasm.Compiler.Wasm.Units.CompiledUnitPublisher(
                    new NetWasm.Compiler.Wasm.Units.CompiledUnitState(null),
                    new NetWasm.Compiler.Wasm.Units.UnitAskedQueryReader(),
                    new NetWasm.Compiler.Wasm.Units.UnitRecordReader(
                        new NetWasm.Compiler.Wasm.Units.UnitCodeRenumberer(new NetWasm.Compiler.Wasm.Emission.NumberOrders.ProgramNumberOrderer()),
                        new NetWasm.Compiler.Wasm.Units.UnitBodyRewriter())),
                Capability<NetWasm.Compiler.Wasm.Emission.ImplicitThrows.IImplicitThrowFolder>("implicitThrows"),
                Capability<NetWasm.Compiler.Wasm.Outlining.IWasmFunctionOutliner>("outliner"),
                new FixedOutlineSelectors(outlines is true ? Selector : null),
                new RequestedExportMethodSelector(),
                Capability<NetWasm.Compiler.Wasm.Emission.CheckedAccesses.IMemoryAccessInstrumenter>("checkedAccesses"),
                WasmRuntimeImports.CreateCatalog(),
                new NetWasm.Compiler.Wasm.Emission.UnusedImports.UnusedRuntimeImportReplacer(
                    new NetWasm.Compiler.Wasm.Emission.UnusedImports.ImportFeatureReader(),
                    new NetWasm.Compiler.Wasm.Emission.UnusedImports.NamedFeatureReader(
                        new NetWasm.Compiler.Wasm.Units.WasmIndexOperandScanner())),
                Capability<IModulePartsReader>("parts", new ModuleParts(
                    ImmutableDictionary<string, int>.Empty, [], [], 0)));
        }

        public WasmModuleEmitter Emitter { get; }
        public NetWasm.Compiler.Wasm.Outlining.IWasmOutlineRegionSelector Selector { get; } = new UnaskedSelector();
        public WasmModuleTarget Target { get; }
        public WasmModuleEmissionResult Result { get; } = new([41, 42], 96);
        public ImmutableArray<WasmFunctionImport> Imports { get; } =
            [new("native", "call", WasmFunctionType.Create(CliValueKind.I4))];
        public WasmExport[] Exports { get; } = [new("visible", 21)];
        public List<(string Capability, object?[] Arguments)> Calls { get; } = [];
        public string? FailureAt { get; init; }
        public string? NativeCallbackExportName { get; init; }
        public string? ComponentExportName { get; init; }
        public InvalidOperationException Failure { get; } = new("capability failure");

        public object?[] Arguments(string capability) =>
            Assert.Single(Calls, call => call.Capability == capability).Arguments;

        // The runtime initializer appender returns the plan it was given, with its functions named.
        private static readonly object AppendedInitializers = new();

        private T Capability<T>(string name, object? result = null) where T : class
        {
            var capability = DispatchProxy.Create<T, RecordingCapability>();
            ((RecordingCapability)(object)capability).InvokeCapability = (method, arguments) =>
            {
                Calls.Add((name, arguments));
                if (FailureAt == name)
                    throw Failure;
                if (name == "nativeCallbacks" && NativeCallbackExportName is { } callbackName)
                {
                    var callbacks = Assert.IsType<ImmutableDictionary<string, int>.Builder>(
                        arguments[2]);
                    callbacks.Add(callbackName, 24);
                }
                if (name == "component" && ComponentExportName is { } componentName)
                {
                    var exports = Assert.IsAssignableFrom<ICollection<WasmExport>>(
                        arguments[1]);
                    exports.Add(new(componentName, 25));
                }
                if (name == "exports" && NativeCallbackExportName is { } nativeExportName)
                {
                    return new WasmExport[] { new(nativeExportName, 24) };
                }
                if (name == "exportValidation")
                {
                    new ModuleExportValidator().Validate(
                        Assert.IsAssignableFrom<IReadOnlyCollection<WasmExport>>(
                            arguments[0]),
                        Assert.IsAssignableFrom<IReadOnlyDictionary<string, int>>(
                            arguments[1]));
                }
                if (result == AppendedInitializers)
                {
                    return Assert.IsType<RuntimeInitializationPlan>(arguments[2]) with
                    {
                        InitializerFunctionIndex = 30,
                        StateInitializerFunctionIndex = 29,
                    };
                }
                if (method.ReturnType != typeof(void) && result is null)
                    throw new InvalidOperationException("unexpected capability result");
                return result;
            };
            return capability;
        }
    }

    // Desktop-only in-memory interface doubles. No proxy or reflection enters
    // the NetWasm product or generated application.
    public class RecordingCapability : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> InvokeCapability { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            InvokeCapability(targetMethod!, args ?? []);
    }

    private sealed class FixedOutlineSelectors(NetWasm.Compiler.Wasm.Outlining.IWasmOutlineRegionSelector? selector) :
        NetWasm.Compiler.Wasm.Outlining.IWasmOutlineRegionSelectorProvider
    {
        public NetWasm.Compiler.Wasm.Outlining.IWasmOutlineRegionSelector? Create(
            IReadOnlyList<WasmFunctionDefinition> functions, int importedFunctionCount) => selector;
    }

    private sealed class UnaskedSelector : NetWasm.Compiler.Wasm.Outlining.IWasmOutlineRegionSelector
    {
        public ImmutableArray<NetWasm.Compiler.Wasm.Outlining.WasmOutlineRegion> Select(
            NetWasm.Compiler.Wasm.Outlining.WasmBody body) => throw new NotSupportedException();
    }

    private sealed class NoStartupPreflights :
        NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup.IStartupPreflightMethodSelector
    {
        public NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup.StartupPreflights Select(
            WasmEmissionRequest request) =>
            NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup.StartupPreflights.None;
    }
}
