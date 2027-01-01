// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class EmissionRequestBuilderTests
{
    private static readonly EntityKey First = new(EmissionFixtures.App, 0x06000011);
    private static readonly EntityKey Second = new(EmissionFixtures.App, 0x06000012);

    [Fact]
    public void APreinitializedTypesInitializerIsNotRun()
    {
        var request = Build(ValidationTestData.Program() with { StaticInitializers = [First, Second] }, EmissionFixtures.Options, First);

        Assert.Equal([Second], request.StaticInitializers);
    }

    [Theory]
    [InlineData(null, CompilerEntryPointKind.RawFunction, WasmModuleProfile.CoreApplication, WasmEntryPointProfile.Process)]
    [InlineData("world.wit", CompilerEntryPointKind.RawFunction, WasmModuleProfile.ComponentCoreModule, WasmEntryPointProfile.Internal)]
    [InlineData("world.wit", CompilerEntryPointKind.ManagedExecutable, WasmModuleProfile.ComponentCoreModule, WasmEntryPointProfile.Process)]
    public void TheWorldAndTheEntryPointChooseTheProfiles(string? wit, CompilerEntryPointKind kind, WasmModuleProfile module,
        WasmEntryPointProfile entry)
    {
        var program = ValidationTestData.Program();
        var contract = wit is null
            ? ComponentBoundaryContract.Empty
            : new("", "", [], [new("", "run", program.EntryPoint!.Key, [], null)]);
        var preparation = new CompilationPreparation(contract, new(program.EntryPoint!, []), [], ReachabilityRoots.Empty,
            null, null, EmissionFixtures.Settings(), PlatformWorldCapabilities.Of(false, false, false));

        var request = Builder().Build(EmissionFixtures.Snapshot, preparation, program, EmissionFixtures.Layouts(),
            EmissionFixtures.Options with { WitPath = wit, EntryPointKind = kind }, ValidationTestData.Lower(program), null);

        Assert.Equal((module, entry), (request.ModuleProfile, request.EntryPointProfile));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACollectorsModuleHasItsWriteBarrierAndKnowsItsWorld(bool barebones)
    {
        var program = ValidationTestData.Program();
        var preparation = new CompilationPreparation(ComponentBoundaryContract.Empty, new(program.EntryPoint!, []), [], ReachabilityRoots.Empty,
            null, null, EmissionFixtures.Settings(), PlatformWorldCapabilities.Of(false, false, false) with { Barebones = barebones });

        var request = Builder().Build(EmissionFixtures.Snapshot, preparation, program,
            EmissionFixtures.Layouts(), EmissionFixtures.Options with { Collector = RuntimeCollector.NetWasmGen },
            ValidationTestData.Lower(program), null);

        Assert.Equal((barebones, true), (request.Barebones, request.ReferenceWriteBarrier));
    }

    // A type can have a descriptor of two kinds, and counts once.
    [Theory]
    [InlineData(4, 2, 3, 1, 4)]
    [InlineData(1, 4, 3, 2, 4)]
    [InlineData(2, 1, 4, 4, 4)]
    [InlineData(2, 1, 3, 4, 4)]
    public void CountsTheTypesSetupRegisters(int declared, int constructed, int value, int metadata, int expected)
    {
        var program = ValidationTestData.Program();
        ManagedLayoutSnapshot layouts = new(
            new([], [], [], [], new(), WasmTargetLayout.Wasm32, 0, 0, 0, 0),
            new(96, [], [], [], [], [], [default(TypeDescriptorLayout) with { TypeId = Numbers.Type(declared) }],
                [default(ConstructedTypeDescriptorLayout) with { TypeId = Numbers.Type(constructed) }],
                [default(ValueTypeDescriptorLayout) with { TypeId = Numbers.Type(value) }], [])
            {
                MetadataTypeDescriptors = [default(MetadataTypeDescriptorLayout) with { TypeId = Numbers.Type(metadata) }],
            });

        var request = Builder().Build(EmissionFixtures.Snapshot, EmissionFixtures.Preparation(program), program, layouts,
            EmissionFixtures.Options, ValidationTestData.Lower(program), null);

        Assert.Equal(expected, request.RegisteredTypeCount);
    }

    [Fact]
    public void AProgramWithoutTypesRegistersNone() =>
        Assert.Equal(0, Build(ValidationTestData.Program(), EmissionFixtures.Options).RegisteredTypeCount);

    [Fact]
    public void RequiresItsCollaborators()
    {
        var locations = EmissionFixtures.Fake<IStackTraceSourceLocationReader>((_, _) => null);

        Assert.Throws<ArgumentNullException>(() => new EmissionRequestBuilder(null!, new RotatingLoops(), new BoundedArrays(false)));
        Assert.Throws<ArgumentNullException>(() => new EmissionRequestBuilder(locations, null!, new BoundedArrays(false)));
        Assert.Throws<ArgumentNullException>(() => new EmissionRequestBuilder(locations, new RotatingLoops(), null!));
    }

    [Fact]
    public void ALibraryHasNoEntryPoint()
    {
        var program = ValidationTestData.Program();
        var preparation = new CompilationPreparation(ComponentBoundaryContract.Empty, new(null, []), [],
            ReachabilityRoots.Empty, null, null, EmissionFixtures.Settings(), PlatformWorldCapabilities.Of(false, false, false));

        var request = Builder().Build(EmissionFixtures.Snapshot, preparation, program, EmissionFixtures.Layouts(),
            EmissionFixtures.Options with { EntryPointKind = CompilerEntryPointKind.Library }, ValidationTestData.Lower(program), null);

        Assert.Equal(WasmEntryPointProfile.None, request.EntryPointProfile);
    }

    [Fact]
    public void NativeCallbacksAreTheAddressedAndTheExportedOnes()
    {
        var plain = Method(0x06000021, null);
        var unnamed = Method(0x06000022, new([], null, false, false));
        var named = Method(0x06000023, new([], "exported", false, false));
        var program = ValidationTestData.Program() with
        {
            NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(unnamed.CanonicalName, unnamed),
            MethodInstances = new[] { plain, unnamed, named }.ToDictionary(method => method.CanonicalName).ToProgramDictionary(),
        };

        var request = Build(program, EmissionFixtures.Options);

        Assert.Equal([unnamed.CanonicalName], request.AddressedNativeCallbacks);
        Assert.Equal(new[] { unnamed.CanonicalName, named.CanonicalName }.Order(StringComparer.Ordinal),
            request.NativeCallbacks.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheOptionsAndTheProgramsRegionsAreCarried()
    {
        using var units = new CompiledUnitState(null);
        var program = ValidationTestData.Program();
        var plain = Build(program, EmissionFixtures.Options);

        var carried = Builder().Build(EmissionFixtures.Snapshot,
            EmissionFixtures.Preparation(program, null, new ProgramExport("run", program.EntryPoint!.Key)), program,
            EmissionFixtures.Layouts(), EmissionFixtures.Options with
            {
                DiagnosticTracePath = "trace",
                StructuredDiagnostics = true,
                Collector = RuntimeCollector.NetWasmGen,
            }, ValidationTestData.Lower(program), units);

        Assert.Equal((false, false, false, null), (plain.CollectManagedMethodMemoryMetrics, plain.StructuredDiagnostics,
            plain.ReferenceWriteBarrier, plain.CompiledUnits));
        Assert.Equal((true, true, true, units), (carried.CollectManagedMethodMemoryMetrics, carried.StructuredDiagnostics,
            carried.ReferenceWriteBarrier, carried.CompiledUnits));
        Assert.False(carried.ReachesFilters);
        // A build with units is the one without them.
        Assert.Equal((false, false), (plain.CreatesBoundedArrays, carried.CreatesBoundedArrays));
        Assert.Equal(program.EntryPoint.Key, carried.RequestedExports["run"]);
        Assert.Equal((new EntityKey(EmissionFixtures.App, 0x06000008), new EntityKey(EmissionFixtures.App, 0x06000009)),
            (carried.EntryPointArgumentFactory!.Value, carried.EntryPointExit!.Value));
        Assert.Equal(LoopRotationPolicy.Guarded, carried.LoopRotation);
        Assert.Same(Locations, carried.SourceLocations);
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Filter, true)]
    [InlineData(CilExceptionRegionKind.Finally, false)]
    public void AFilterInAnyMethodIsReported(CilExceptionRegionKind kind, bool filters)
    {
        var program = ValidationTestData.Program();
        var body = ValidationTestData.ManagedMethodBody(
            [
                new(0, 1, CilOperation.Nop, new CilOperand.None()),
                new(1, 2, filters ? CilOperation.EndFilter : CilOperation.Nop, new CilOperand.None()),
                new(2, 3, filters ? CilOperation.Nop : CilOperation.EndFinally, new CilOperand.None()),
                new(3, 4, CilOperation.Return, new CilOperand.None()),
            ],
            exceptionRegions: [new(kind, 0, 1, 2, 1, null, filters ? 1 : null)]);

        var request = Builder().Build(EmissionFixtures.Snapshot, EmissionFixtures.Preparation(program),
            program with { ConstructedMethods = new[] { body }.ToDictionary(_ => "c").ToProgramDictionary() },
            EmissionFixtures.Layouts(), EmissionFixtures.Options, ValidationTestData.Lower(program), null);

        Assert.Equal(filters, request.ReachesFilters);
    }

    // An edit may bring the first one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHotReloadBuildCountsOnFilters(bool hotReload)
    {
        var program = ValidationTestData.Program();

        var request = Build(program, EmissionFixtures.Options with { HotReloadAssemblies = hotReload ? ["App"] : [] });

        Assert.Equal(hotReload, request.ReachesFilters);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void AHotReloadBuildWithoutNamesPreloadsNone(bool hotReload, bool names, bool preloads)
    {
        var options = EmissionFixtures.Options with { HotReloadAssemblies = hotReload ? ["App"] : [], EmitTypeNames = names };

        Assert.Equal(preloads, Build(ValidationTestData.Program(), options).PreloadsTypeNames);
    }

    // An edit may bring the first array with lower bounds as well.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void AnArrayWithLowerBoundsIsReported(bool created, bool hotReload, bool expected)
    {
        var program = ValidationTestData.Program();

        var request = Builder(created).Build(EmissionFixtures.Snapshot, EmissionFixtures.Preparation(program), program,
            EmissionFixtures.Layouts(), EmissionFixtures.Options with { HotReloadAssemblies = hotReload ? ["App"] : [] },
            ValidationTestData.Lower(program), null);

        Assert.Equal(expected, request.CreatesBoundedArrays);
    }

    private sealed class BoundedArrays(bool created) : IBoundedArrayCreationFinder
    {
        public bool Finds(ReachableProgram program) => created;
    }

    private static readonly ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> Locations =
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty.Add(First, []);

    private static WasmEmissionRequest Build(ReachableProgram program, CompilerOptions options, params EntityKey[] preinitialized) =>
        Builder().Build(EmissionFixtures.Snapshot, EmissionFixtures.Preparation(program), program,
            EmissionFixtures.Layouts(preinitialized), options, ValidationTestData.Lower(program), null);

    private static EmissionRequestBuilder Builder(bool boundedArrays = false) => new(
        EmissionFixtures.Fake<IStackTraceSourceLocationReader>((_, _) => Locations), new RotatingLoops(), new BoundedArrays(boundedArrays));

    private static MethodInstanceModel Method(int token, NativeCallbackDeclaration? callback)
    {
        var definition = ValidationTestData.Method() with
        {
            Key = new(EmissionFixtures.App, token),
            Name = $"M{token:x}",
            NativeCallback = callback,
        };
        return new(definition, CliTypeIdentity.Named(EmissionFixtures.App, "", "Unit", false), [], definition.Signature);
    }

    // The policies' choices are their own; this one marks that they were asked last.
    private sealed class RotatingLoops : IEmissionPolicySelector
    {
        public WasmEmissionRequest Select(WasmEmissionRequest request, WasmOptimizationSettings settings) =>
            request with { LoopRotation = LoopRotationPolicy.Guarded };
    }
}
