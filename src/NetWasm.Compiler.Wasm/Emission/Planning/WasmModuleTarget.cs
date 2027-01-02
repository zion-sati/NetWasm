// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record WasmModuleTarget(
    WasmEmissionRequest Request,
    WasmModulePlan Plan,
    ModuleDataPlan ModuleData,
    ImmutableDictionary<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration>
        HostCallbacks)
{
    // The build ID that binds the module to its symbols sidecars.
    public string BuildId { get; init; } = "";

    public InstructionModuleTarget Instructions { get; init; } = new(
        Plan.FunctionIndices,
        Plan.InteropImports,
        ModuleData,
        Lookups.Of(Request.DispatchCallSites),
        Lookups.Of(Request.TypeTestSites),
        Lookups.Whole(Request.CallableMethods),
        Lookups.Whole<IReadOnlyList<CliTypeIdentity>>(Request.DelegateTypes),
        Plan.StackTraceMethods,
        Plan.RuntimeImportSelection,
        Plan.Finalization,
        Lookups.Of(Request.ManagedCallSites),
        new InstructionModulePlans
        {
            HostCallbacks = HostCallbacks,
            JavaScriptAsyncBindings = Request.JavaScriptAsyncBindings,
            ObjectArrayDelegateAdapters = Request.ObjectArrayDelegateAdapters,
            MemberExecution = Request.MemberExecution,
            NativeImports = Plan.NativeImports,
            NativeCallbacks = Plan.NativeCallbacks,
        },
        Request.CollectManagedMethodMemoryMetrics,
        Request.EnableAddressTakenAggregatePromotion)
    {
        SharedObjectDispatch = Request.SharedObjectDispatch,
        SharedArrays = Request.SharedArrays,
        ManagedByRefEffects = Lookups.Of(Request.ManagedByRefEffects.Methods),
        FinalizableTypes = new NumberedTypeMembership(Plan.Finalization.FinalizableTypeIds),
        StackTraceLookups = StackTraceMethodLookups.Of(Plan.StackTraceMethods),
        StaticInitializerGuards = Lookups.Of(ModuleData.StaticInitializerGuards),
        ExceptionMetadata = Lookups.Of(ModuleData.ExceptionMetadata),
        BranchPrefixDuplication = Request.BranchPrefixDuplication,
        EnableAggregateReferenceLanes = Request.EnableAggregateReferenceLanes,
        EnableArrayMetadataCaching = Request.EnableArrayMetadataCaching,
        HoistArrayNullChecks = Request.HoistArrayNullChecks,
        LoopRotation = Request.LoopRotation,
        EliminateArrayStoreChecks = Request.EliminateArrayStoreChecks,
        ScalarCallPreservation = Request.ScalarCallPreservation,
        InlineSmallBlockOperations = Request.InlineSmallBlockOperations,
        RelaxedSimd = Request.RelaxedSimd,
        InlineArrayData = Request.InlineArrayData,
        InlineObjectAllocation = Request.InlineObjectAllocation,
        ReachesFilters = Request.ReachesFilters,
        CreatesBoundedArrays = Request.CreatesBoundedArrays,
        RootMaps = Lookups.Of(Request.Methods.Values.Select(method =>
                (ManagedMethodBodyKey.Resolve(method), Request.RootMaps[method.Header.Method.Key]))
            .Concat(Request.ConstructedMethods.Select(pair =>
                (ManagedMethodBodyKey.Resolve(pair.Value), Request.ConstructedRootMaps[pair.Key])))
            .ToImmutableDictionary(item => item.Item1, item => item.Item2, StringComparer.Ordinal)),
    };
}

internal sealed record InstructionModuleTarget(
    FunctionIndexMap FunctionIndices,
    InteropImportPlan InteropImports,
    ModuleDataPlan ModuleData,
    IEntryLookup<string, DispatchCallSiteModel> DispatchCallSites,
    IEntryLookup<string, TypeTestSiteModel> TypeTestSites,
    IWholeRead<IReadOnlyDictionary<string, MethodInstanceModel>> CallableMethods,
    IWholeRead<IReadOnlyList<CliTypeIdentity>> DelegateTypes,
    StackTraceMethodPlan StackTraceMethods,
    RuntimeImportSelection RuntimeImportSelection,
    FinalizationPlan Finalization,
    IEntryLookup<ManagedCallSiteKey, ManagedCallSite> ManagedCallSites,
    InstructionModulePlans Plans,
    bool CollectManagedMethodMemoryMetrics = false,
    bool EnableAddressTakenAggregatePromotion = false)
{
    public BranchPrefixDuplicationPolicy BranchPrefixDuplication { get; init; }
    public bool EnableAggregateReferenceLanes { get; init; }
    public bool EnableArrayMetadataCaching { get; init; }
    public bool HoistArrayNullChecks { get; init; }
    public LoopRotationPolicy LoopRotation { get; init; }
    public bool EliminateArrayStoreChecks { get; init; }
    public ScalarCallPreservationPolicy ScalarCallPreservation { get; init; }
    public bool InlineSmallBlockOperations { get; init; }
    public bool RelaxedSimd { get; init; }
    public bool InlineArrayData { get; init; }
    public bool InlineObjectAllocation { get; init; }
    public bool ReachesFilters { get; init; } = true;
    public bool CreatesBoundedArrays { get; init; } = true;
    public LibraryAllocationFunctions LibraryAllocations { get; init; }
    public ObjectAllocationPolicy ObjectAllocation => new(RuntimeImportSelection, InlineObjectAllocation) { Library = LibraryAllocations };

    // What a method's emission reads of the plans.
    public MethodPlanLookups MethodPlans { get; init; } = MethodPlanLookups.Of(Plans);

    // The shared body each of object's virtual calls uses at its many-target sites, by declaration. A site's use
    // of it follows from its own target count (SharedDispatchPolicy), which a unit's answers record.
    public IReadOnlyDictionary<string, MethodInstanceModel> SharedObjectDispatch { get; init; } =
        ImmutableDictionary<string, MethodInstanceModel>.Empty;
    // The shared arrays the program allocates and their GetType (SharedArrayShapes); null when it allocates none. GetType
    // of an object of unknown type asks for them, so every unit's emission depends on them (TargetPlans).
    public SharedArrayPlan? SharedArrays { get; init; }
    // What each array holds, where the program checks its array stores without a runtime.
    public ImmutableArray<ArrayStoreRuns> ArrayStores { get; init; } = [];
    // What a test for a type compares with, by the type's canonical name (TypeTestRunLookup).
    public IEntryLookup<string, TypeTestRuns> TypeTests { get; init; } = Lookups.NoEntries<string, TypeTestRuns>();
    public IEntryLookup<string, MethodRootMap> RootMaps { get; init; } = Lookups.NoEntries<string, MethodRootMap>();
    public IEntryLookup<string, ManagedByRefMethodEffects> ManagedByRefEffects { get; init; } =
        Lookups.NoEntries<string, ManagedByRefMethodEffects>();

    // What a method's emission looks up in the module's plans, one entry at a time; the
    // plans themselves serve the module's own emission.
    public IMembership<NumberedType> FinalizableTypes { get; init; } = Lookups.NoItems<NumberedType>();
    public StackTraceMethodLookups StackTraceLookups { get; init; } = StackTraceMethodLookups.None;
    public IEntryLookup<string, StaticInitializerGuard> StaticInitializerGuards { get; init; } =
        Lookups.NoEntries<string, StaticInitializerGuard>();
    public IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> ExceptionMetadata { get; init; } =
        Lookups.NoEntries<StructuredExceptionGroupKey, ExceptionGroupMetadata>();

    // This target with other plans, which its methods read too.
    public InstructionModuleTarget With(InstructionModulePlans plans) =>
        this with { Plans = plans, MethodPlans = MethodPlanLookups.Of(plans) };
}

internal interface IWasmModuleTargetFactory
{
    WasmModuleTarget Create(WasmEmissionRequest request);
}

internal sealed class WasmModuleTargetFactory(
IWasmModulePlanner planner,
IModuleDataPlanner moduleDataPlanner,
ISymbolBuildIdCalculator buildIds,
IStructuredMethodEmissionPlanner methodEmissions,
IStaticInitializerFunctionPlanner staticInitializers,
IJSImportForwarderPlanner jsImportForwarders,
IFunctionNumberer functionNumbers,
ITypeTestRunPlanner typeTests,
ILibraryAllocationFunctionPlanner libraryAllocations,
IArrayStoreRunPlanner arrayStores) : IWasmModuleTargetFactory
{
    public WasmModuleTarget Create(WasmEmissionRequest request)
    {
        var plannedMethods = methodEmissions.Plan(request);
        var plan = jsImportForwarders.Plan(request, planner.Build(request, plannedMethods));
        var buildId = buildIds.Calculate(
            request.Sidecars?.TypeSymbolsDigest ?? [],
            plan.StackTraceMethods.Symbols);
        var moduleData = staticInitializers.Build(request, plan, moduleDataPlanner.Build(
            plannedMethods,
            request.StaticInitializers,
            request.ConstructedStaticInitializers,
            request.NativeCallbacks.Count != 0 && request.ReservesCallbackReadiness,
            request.Sidecars is { DescriptorSlotAddress: int slot } sidecars
                ? new SidecarDescriptor(
                    slot,
                    // Names a program reads lazily too, so the flag says whether it may wait to load them.
                    (sidecars.LoadTypeSymbols && request.LoadsSymbols
                        ? SidecarDescriptor.TypeSymbolsFlag : 0) |
                    (plan.StackTraceMethods.Symbols.IsEmpty ? 0 : SidecarDescriptor.MethodSymbolsFlag),
                    buildId,
                    sidecars.ProgramFileName)
                : null,
            request.Numbers));
        var running = functionNumbers.Number(plan, moduleData, request.Numbers);
        var target = new WasmModuleTarget(
            request,
            running.IsEmpty ? plan : plan with { FunctionIndices = plan.FunctionIndices with { RunningIndices = running } },
            moduleData with
            {
                NextAddress = moduleData.StaticDataEnd,
                StaticDataEnd = request.Numbers.EndAddress ?? checked(moduleData.StaticDataEnd + request.PatchReserve.DataBytes),
            },
            request.HostCallbacks.ToImmutableDictionary(
                callback => (callback.ImportMethod, callback.ParameterIndex)))
        {
            BuildId = buildId,
        };
        return target with
        {
            Instructions = target.Instructions with
            {
                TypeTests = new TypeTestRunLookup(request.TypeTestSites.Values, typeTests),
                ArrayStores = arrayStores.Plan(request.ArrayStoreTests),
                LibraryAllocations = libraryAllocations.Plan(request.Methods, target.Plan.FunctionIndices),
            },
        };
    }
}
