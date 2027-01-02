// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

public sealed class WasmModuleTargetFactoryTests
{
    [Fact]
    public void CreatesOneImmutableTargetFromTheEmissionRequest()
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program));
        var byRefEffects = new ManagedByRefEffects(
            System.Collections.Immutable.ImmutableDictionary<string,
                ManagedByRefMethodEffects>.Empty.Add(
                    "method",
                    new([0], [], [])));
        request = request with { ManagedByRefEffects = byRefEffects };
        var layouts = new RecordingLayoutProvider();
        var factory = new WasmModuleTargetFactory(
            TestWasmModulePlanner.Create(
                program, new FakeIntrinsics(), WasmRuntimeImports.CreateCatalog(),
                new DisabledStackTraceMethodPlanBuilder(), new FinalizationPlanBuilder(layouts, new FakeIntrinsics())),
            new ModuleDataPlanner(
                layouts,
                layouts,
                ExceptionGroupShapes.Enumerator(),
                new StructuredExceptionGroupKeyFactory(), ExceptionGroupShapes.Funclets(), ExceptionGroupShapes.Tables(), new StaticDataAllocatorFactory()),
            new SymbolBuildIdCalculator(),
            new TestStructuredMethodEmissionPlanner(new ManagedMethodIdentityFactory(), new TestCilTypeIdentityResolver()),
            new StaticInitializerFunctionPlanner(new StaticInitializerFailurePlanner(layouts, program, new StaticDataAllocatorFactory())),
            new JSImportForwarderPlanner(program),
            new FunctionNumberer(new WasmFunctionSymbolBuilder()),
            new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer())), new NoLibraryAllocations(), new ArrayStoreRunPlanner(layouts, new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer()))));

        var target = factory.Create(request);

        Assert.Same(request, target.Request);
        // A hot-reload build's static data ends after the room its patches fill.
        Assert.Equal(target.ModuleData.StaticDataEnd + PatchReserve.HotReload.DataBytes,
            factory.Create(request with { PatchReserve = PatchReserve.HotReload }).ModuleData.StaticDataEnd);
        Assert.Equal(target.Plan.FunctionIndices, target.Instructions.FunctionIndices);
        Assert.Equal(target.ModuleData, target.Instructions.ModuleData);
        Assert.Same(target.Plan.NativeImports, target.Instructions.Plans.NativeImports);
        Assert.True(target.Instructions.ManagedByRefEffects.TryGetValue("method", out var effects));
        Assert.Same(byRefEffects.Methods["method"], effects);
        // A method's emission looks up the module's plans through the target.
        Assert.All(target.ModuleData.ExceptionMetadata, pair =>
            Assert.Equal(pair.Value, target.Instructions.ExceptionMetadata.Required(pair.Key)));
        Assert.All(target.ModuleData.StaticInitializerGuards, pair =>
            Assert.Same(pair.Value, target.Instructions.StaticInitializerGuards.Required(pair.Key)));
        Assert.True(target.Instructions.RootMaps.TryGetValue(
            ManagedMethodBodyKey.Resolve(request.Methods.Values.Single()), out var rootMap));
        Assert.Same(request.RootMaps.Values.Single(), rootMap);
        Assert.Same(request.CallableMethods, target.Instructions.CallableMethods.Read());
    }

    [Fact]
    public void IncludesConstructedMethodsInModuleDataOrdering()
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program));
        var constructed = request.Methods.Values.Single();
        request = request with
        {
            ConstructedMethods = new Dictionary<string, StructuredMethod>
            {
                ["constructed"] = constructed,
            },
            ConstructedRootMaps = new Dictionary<string, MethodRootMap>
            {
                ["constructed"] = request.RootMaps.Values.Single(),
            },
        };
        var layouts = new RecordingLayoutProvider();
        var factory = new WasmModuleTargetFactory(
            TestWasmModulePlanner.Create(
                program, new FakeIntrinsics(), WasmRuntimeImports.CreateCatalog(),
                new DisabledStackTraceMethodPlanBuilder(), new FinalizationPlanBuilder(layouts, new FakeIntrinsics())),
            new ModuleDataPlanner(
                layouts,
                layouts,
                ExceptionGroupShapes.Enumerator(),
                new StructuredExceptionGroupKeyFactory(), ExceptionGroupShapes.Funclets(), ExceptionGroupShapes.Tables(), new StaticDataAllocatorFactory()),
            new SymbolBuildIdCalculator(),
            new TestStructuredMethodEmissionPlanner(new ManagedMethodIdentityFactory(), new TestCilTypeIdentityResolver()),
            new StaticInitializerFunctionPlanner(new StaticInitializerFailurePlanner(layouts, program, new StaticDataAllocatorFactory())),
            new JSImportForwarderPlanner(program),
            new FunctionNumberer(new WasmFunctionSymbolBuilder()),
            new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer())), new NoLibraryAllocations(), new ArrayStoreRunPlanner(layouts, new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer()))));

        var target = factory.Create(request);

        Assert.Equal(
            "constructed",
            Assert.Single(target.Plan.OrderedConstructedMethods).CanonicalName);
    }
    // A program also reads type names lazily, so the descriptor's type-symbols flag says whether it may wait to load
    // them: a process entry may, and so may a raw module, whose JavaScript host completes the read; a module whose
    // initialization runs in a synchronous WIT export's task may not.
    [Theory]
    [InlineData(WasmEntryPointProfile.Process, false, true)]
    [InlineData(WasmEntryPointProfile.None, false, false)]
    [InlineData(WasmEntryPointProfile.None, true, true)]
    public void TheTypeSymbolsFlagFollowsWhetherTheProgramMayWait(
        WasmEntryPointProfile profile, bool rawModule, bool flagged)
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program)) with
        {
            EntryPointProfile = profile,
            UseJavaScriptExportBoundary = rawModule,
            ComponentContract = new("example:component@1", "component", [],
                [new("example:component/api@1.0.0", "run", EntryKey, [],
                    new(CanonicalAbiTypeKind.S32, CliTypeIdentity.FromStackKind(CliValueKind.I4)))
                    { Kind = CanonicalAbiFunctionKind.Function }]),
            Sidecars = new WasmSidecarRequest("App.wasm", true, [], 4096),
        };

        var target = CreateFactory(program).Create(request);

        var descriptor = target.ModuleData.DataSegments.Single(segment =>
            segment.Address == target.ModuleData.SidecarDescriptorAddress);
        Assert.Equal(flagged ? SidecarDescriptor.TypeSymbolsFlag : 0,
            BinaryPrimitives.ReadInt32LittleEndian(descriptor.Data.AsSpan()) & SidecarDescriptor.TypeSymbolsFlag);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMethodSymbolsFlagFollowsWhetherThePlanNamesMethods(bool named)
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program)) with
        {
            Sidecars = new WasmSidecarRequest("App.wasm", false, [], 4096),
        };
        var stackTraces = StackTraceMethodPlan.Disabled with
        {
            Symbols = named ? [new(1, "Example.Program.Main()")] : [],
        };

        var target = CreateFactory(program, new FixedStackTraceMethodPlanBuilder(stackTraces)).Create(request);

        var descriptor = target.ModuleData.DataSegments.Single(segment =>
            segment.Address == target.ModuleData.SidecarDescriptorAddress);
        Assert.Equal(named ? SidecarDescriptor.MethodSymbolsFlag : 0,
            BinaryPrimitives.ReadInt32LittleEndian(descriptor.Data.AsSpan()) & SidecarDescriptor.MethodSymbolsFlag);
        Assert.Same(stackTraces, target.Instructions.StackTraceMethods);
    }

    [Fact]
    public void AHostCallbackIsFoundByItsImportAndParameter()
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program));
        var callback = new HostCallbackDeclaration(EntryKey, 2, request.CallableMethods.Values.First());

        var target = CreateFactory(program).Create(request with { HostCallbacks = [callback] });

        var found = Assert.Single(target.Instructions.Plans.HostCallbacks);
        Assert.Equal((EntryKey, 2), found.Key);
        Assert.Same(callback, found.Value);
    }

    // A named callback first waits for the runtime to be ready, which a barebones module has none of.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyACallbackOfAProgramWithARuntimeReadsWhetherItIsReady(bool barebones)
    {
        var program = new FakeProgram();
        var request = WithEntryPointCallable(CreateEmissionRequest(program));
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var definition = program.GetMethod(EntryKey) with
        {
            Key = Key(0x06000071),
            Name = "Callback",
            Signature = signature,
            RelativeVirtualAddress = 1,
            NativeCallback = new([], "run", false, false),
        };
        var callback = new MethodInstanceModel(
            definition, new TestCilTypeIdentityResolver().Resolve(definition.DeclaringType), [], signature);

        var target = CreateFactory(program).Create(request with
        {
            ReservesCallbackReadiness = !barebones,
            NativeCallbacks = System.Collections.Immutable.ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(
                callback.CanonicalName, callback),
        });

        Assert.Equal(!barebones, target.ModuleData.NativeCallbackReadinessAddress is not null);
    }

    private static WasmModuleTargetFactory CreateFactory(
        FakeProgram program, IStackTraceMethodPlanBuilder? stackTraces = null)
    {
        var layouts = new RecordingLayoutProvider();
        return new WasmModuleTargetFactory(
            TestWasmModulePlanner.Create(
                program, new FakeIntrinsics(), WasmRuntimeImports.CreateCatalog(),
                stackTraces ?? new DisabledStackTraceMethodPlanBuilder(),
                new FinalizationPlanBuilder(layouts, new FakeIntrinsics())),
            new ModuleDataPlanner(
                layouts,
                layouts,
                ExceptionGroupShapes.Enumerator(),
                new StructuredExceptionGroupKeyFactory(), ExceptionGroupShapes.Funclets(), ExceptionGroupShapes.Tables(), new StaticDataAllocatorFactory()),
            new SymbolBuildIdCalculator(),
            new TestStructuredMethodEmissionPlanner(new ManagedMethodIdentityFactory(), new TestCilTypeIdentityResolver()),
            new StaticInitializerFunctionPlanner(new StaticInitializerFailurePlanner(layouts, program, new StaticDataAllocatorFactory())),
            new JSImportForwarderPlanner(program),
            new FunctionNumberer(new WasmFunctionSymbolBuilder()),
            new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer())), new NoLibraryAllocations(), new ArrayStoreRunPlanner(layouts, new TypeTestRunPlanner(layouts, new NullableTypeResolver(), new TypeRunFinder(new ProgramNumberOrderer()))));
    }

    private static WasmEmissionRequest WithEntryPointCallable(WasmEmissionRequest request)
    {
        var method = request.EntryPoint!;
        var instance = new MethodInstanceModel(
            method,
            new TestCilTypeIdentityResolver().Resolve(method.DeclaringType),
            [],
            method.Signature);
        var identity = new ManagedMethodIdentityFactory().Create(instance);
        var callables = new Dictionary<string, MethodInstanceModel>(StringComparer.Ordinal);
        foreach (var callable in request.CallableMethods)
        {
            callables.Add(callable.Key, callable.Value);
        }

        callables[identity.CanonicalName] = instance;
        return request with { CallableMethods = callables };
    }

    private sealed class FixedStackTraceMethodPlanBuilder(StackTraceMethodPlan plan) : IStackTraceMethodPlanBuilder
    {
        public StackTraceMethodPlan Build(
            bool enabled,
            ImmutableArray<EntityKey> directMethods,
            ImmutableArray<StackTraceConstructedMethod> constructedMethods,
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sourceLocations, StackTraceNumbers? running) => plan;
    }
}
