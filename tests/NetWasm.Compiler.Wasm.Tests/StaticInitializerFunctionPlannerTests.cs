// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class StaticInitializerFunctionPlannerTests
{
    [Fact]
    public void EmptyGuardSetIsPayAsUsedAndInvalidRequestsFailBeforeMetadataAccess()
    {
        var metadata = new Metadata();
        var planner = Assert.IsAssignableFrom<IStaticInitializerFunctionPlanner>(new StaticInitializerFunctionPlanner(new StaticInitializerFailurePlanner(metadata, metadata, new StaticDataAllocatorFactory())));
        var request = CreateEmissionRequest();
        var functions = Functions(new([], [], [], []));
        Assert.Throws<ArgumentNullException>(() => planner.Build(null!, functions, ModuleDataPlan.Empty));
        Assert.Throws<ArgumentNullException>(() => planner.Build(request, null!, ModuleDataPlan.Empty));
        Assert.Throws<ArgumentNullException>(() => planner.Build(request, functions, null!));
        Assert.Same(ModuleDataPlan.Empty, planner.Build(request, functions, ModuleDataPlan.Empty));
        Assert.Empty(metadata.Strings);
    }

    [Fact]
    public void DirectAndClosedInitializersKeepFourByteGuardsAndShareCatchMetadataAndFailureConstruction()
    {
        var metadata = new Metadata();
        var planner = Assert.IsAssignableFrom<IStaticInitializerFunctionPlanner>(new StaticInitializerFunctionPlanner(new StaticInitializerFailurePlanner(metadata, metadata, new StaticDataAllocatorFactory())));
        var request = CreateEmissionRequest();
        var structured = request.Methods[EntryKey];
        var direct = new MethodInstanceModel(metadata.GetMethod(EntryKey),
            CliTypeIdentity.Named(Assembly, "Test", "Owner", false), [], metadata.GetMethod(EntryKey).Signature);
        var closed = new MethodInstanceModel(direct.Definition,
            CliTypeIdentity.GenericInstantiation(direct.DeclaringType, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]), [], direct.Signature);
        request = request with
        {
            Methods = ImmutableDictionary<EntityKey, NetWasm.Compiler.ControlFlow.Structured.StructuredMethod>.Empty.Add(EntryKey,
                structured with { Header = structured.Header with { Method = direct.Definition, MethodInstance = direct } }),
            MethodInstances = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(closed.CanonicalName, closed),
        };
        var functions = Functions(new(
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(EntryKey, new(61)).Add(ConstructorKey, new(62)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(closed.CanonicalName, new(63)), [], []));
        var key = StaticInitializerGuard.KeyFor(EntryKey);
        var data = ModuleDataPlan.Empty with
        {
            StaticDataEnd = 249,
            StaticInitializerGuards = ImmutableDictionary<string, StaticInitializerGuard>.Empty
                .Add(key, new(240, EntryKey, null)).Add(closed.CanonicalName, new(244, null, closed.CanonicalName)),
        };

        var result = planner.Build(request, functions, data);

        Assert.Equal(240, result.StaticInitializerGuards[key].Address.Value);
        Assert.Equal(244, result.StaticInitializerGuards[closed.CanonicalName].Address.Value);
        Assert.Equal(100, result.StaticInitializerGuards[key].FunctionIndex.Value);
        Assert.Equal(101, result.StaticInitializerGuards[closed.CanonicalName].FunctionIndex.Value);
        var generated = Assert.IsType<StaticInitializerFunctionPlan>(result.StaticInitializerFunctions);
        Assert.Equal(new StaticInitializationFailurePlan(252, 102), generated.Failure);
        var traced = planner.Build(request with { EmitStackTrace = true }, functions, data);
        Assert.Equal(new StaticInitializationFailurePlan(252, 102, KeepsStackTrace: true), traced.StaticInitializerFunctions!.Failure);
        Assert.Equal([100, 101], generated.Initializers.Select(item => item.FunctionIndex));
        Assert.Equal([61, 63], generated.Initializers.Select(item => item.InitializerIndex));
        Assert.Equal([key, closed.CanonicalName], generated.Initializers.Select(item => item.Key));
        Assert.Empty(metadata.Strings);
        var segment = Assert.Single(result.DataSegments);
        Assert.Equal(252, segment.Address);
        Assert.Equal(7, BinaryPrimitives.ReadInt32LittleEndian(segment.Data.AsSpan()));
        Assert.Equal(256, result.StaticDataEnd);
        Assert.Null(data.StaticInitializerFunctions);
    }

    // A program without exceptions has no exception type to find.
    [Fact]
    public void InitializersOfAProgramWhoseBarebonesHaveNoFailure()
    {
        var functions = Functions(new(
            ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(EntryKey, new(61)), [], [], []));
        var key = StaticInitializerGuard.KeyFor(EntryKey);
        var data = ModuleDataPlan.Empty with
        {
            StaticDataEnd = 249,
            StaticInitializerGuards = ImmutableDictionary<string, StaticInitializerGuard>.Empty.Add(key, new(240, EntryKey, null)),
        };

        var result = new StaticInitializerFunctionPlanner(new NoStaticInitializerFailures()).Build(CreateEmissionRequest(), functions, data);

        var plan = Assert.IsType<StaticInitializerFunctionPlan>(result.StaticInitializerFunctions);
        Assert.Null(plan.Failure);
        Assert.Equal([new StaticInitializerFunction(key, 100, 61, 240)], plan.Initializers);
        Assert.Equal(100, result.StaticInitializerGuards[key].FunctionIndex.Value);
        Assert.Equal(249, result.StaticDataEnd);
        Assert.Empty(result.DataSegments);
    }

    [Fact]
    public void NeedsItsParts()
    {
        var metadata = new Metadata();
        var allocators = new StaticDataAllocatorFactory();
        var failures = new StaticInitializerFailurePlanner(metadata, metadata, allocators);

        Assert.Throws<ArgumentNullException>("failures", () => new StaticInitializerFunctionPlanner(null!));
        Assert.Throws<ArgumentNullException>("descriptors", () => new StaticInitializerFailurePlanner(null!, metadata, allocators));
        Assert.Throws<ArgumentNullException>("types", () => new StaticInitializerFailurePlanner(metadata, null!, allocators));
        Assert.Throws<ArgumentNullException>("allocators", () => new StaticInitializerFailurePlanner(metadata, metadata, null!));
        Assert.Throws<ArgumentNullException>("data", () => failures.Plan(null!, 0, CreateEmissionRequest()));
        Assert.Throws<ArgumentNullException>("request", () => failures.Plan(ModuleDataPlan.Empty, 0, null!));
    }

    private static WasmModulePlan Functions(FunctionIndexMap indices) => new(
        default, FinalizationPlan.Empty, [], [], [], StackTraceMethodPlan.Disabled, [], indices,
        new([], default, default, default, default))
    { StaticInitializerFunctionBase = 100 };

    private sealed class Metadata : ITypeDescriptorSource, ITypeRepository, IMethodRepository, IStaticDataLayout
    {
        public List<string> Strings { get; } = [];
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors =>
            [new(TypeKey, 7, 0, 32, [], null), new(StringTypeKey, 8, 7, 40, [], null)];
        public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => [];
        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "System",
            key == TypeKey ? "Exception" : "TypeInitializationException", false, [], [EntryKey, ConstructorKey]);
        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, StringTypeKey,
            key == EntryKey ? ".cctor" : ".ctor", key == EntryKey,
            key == EntryKey ? MethodSignatureModel.Create(CliValueKind.Void)
                : MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.ManagedReference), 1);
        public StringLayout GetStringLayout(string value)
        {
            Strings.Add(value);
            return new(320 + Strings.Count * 40, value.Length, 8);
        }
        public int StaticDataEnd => 240;
        public int StaticRootTableAddress => 0;
        public ImmutableArray<DataSegment> DataSegments => [];
    }
}
