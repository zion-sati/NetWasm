// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record WasmModulePlan(
    RuntimeImportSelection RuntimeImportSelection,
    FinalizationPlan Finalization,
    ImmutableArray<WasmFunctionImport> RuntimeImports,
    ImmutableArray<ManagedDefinitionEmission> OrderedMethods,
    ImmutableArray<ManagedMethodIdentity> OrderedConstructedMethods,
    StackTraceMethodPlan StackTraceMethods,
    ImmutableArray<MethodInstanceModel> DelegateInvokes,
    FunctionIndexMap FunctionIndices,
    InteropImportPlan InteropImports)
{
    public int StaticInitializerFunctionBase { get; init; }
    public NativeImportPlan NativeImports { get; init; } = NativeImportPlan.Empty;
    public NativeCallbackPlan NativeCallbacks { get; init; } = NativeCallbackPlan.Empty;
    public ImmutableArray<MethodInstanceModel> JSImportForwarders { get; init; } = [];
    // The shared virtual dispatch functions, which follow the delegate helpers.
    public ImmutableArray<SharedVirtualDispatchPlan> SharedVirtualDispatches { get; init; } = [];
}

internal sealed class WasmModulePlanner(
    ISharedVirtualDispatchPlanner sharedDispatches,
    ICalledIntrinsicReader calledIntrinsics,
    IFinalizationPlanBuilder finalizationPlans,
    IRuntimeImportSelector runtimeImportSelector,
    IRuntimeImportResolver runtimeImports,
    IInteropImportPlanner interopImports,
    IFunctionImportPlacer functionImports,
    IManagedDefinitionOrderer definitionOrder,
    IStackTraceFramePlanner stackTraceFrames,
    IDelegateInvokeFinder delegateInvokes,
    IFunctionIndexAllocator functionIndices,
    IInteropConversionBinder conversions,
    IWasmModulePlanInvariantValidator invariants) : IWasmModulePlanner
{
    private readonly ISharedVirtualDispatchPlanner _sharedDispatches = sharedDispatches ??
        throw new ArgumentNullException(nameof(sharedDispatches));
    private readonly ICalledIntrinsicReader _calledIntrinsics = calledIntrinsics ?? throw new ArgumentNullException(nameof(calledIntrinsics));
    private readonly IFinalizationPlanBuilder _finalizationPlans = finalizationPlans ??
        throw new ArgumentNullException(nameof(finalizationPlans));
    private readonly IRuntimeImportSelector _runtimeImportSelector = runtimeImportSelector ??
        throw new ArgumentNullException(nameof(runtimeImportSelector));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IInteropImportPlanner _interopImports = interopImports ?? throw new ArgumentNullException(nameof(interopImports));
    private readonly IFunctionImportPlacer _functionImports = functionImports ?? throw new ArgumentNullException(nameof(functionImports));
    private readonly IManagedDefinitionOrderer _definitionOrder = definitionOrder ?? throw new ArgumentNullException(nameof(definitionOrder));
    private readonly IStackTraceFramePlanner _stackTraceFrames = stackTraceFrames ?? throw new ArgumentNullException(nameof(stackTraceFrames));
    private readonly IDelegateInvokeFinder _delegateInvokes = delegateInvokes ?? throw new ArgumentNullException(nameof(delegateInvokes));
    private readonly IFunctionIndexAllocator _functionIndices = functionIndices ?? throw new ArgumentNullException(nameof(functionIndices));
    private readonly IInteropConversionBinder _conversions = conversions ?? throw new ArgumentNullException(nameof(conversions));
    private readonly IWasmModulePlanInvariantValidator _invariants = invariants ?? throw new ArgumentNullException(nameof(invariants));

    public WasmModulePlan Build(
        WasmEmissionRequest request,
        ImmutableArray<StructuredMethodEmission> methodEmissions)
    {
        ArgumentNullException.ThrowIfNull(request);
        var calledIntrinsics = _calledIntrinsics.Read(methodEmissions);
        var finalization = _finalizationPlans.Build(methodEmissions);
        var selection = _runtimeImportSelector.Select(request, finalization, calledIntrinsics);
        var runtimeImports = _runtimeImports.Resolve(selection);
        var interop = _interopImports.Build(request, runtimeImports.Length);
        var imports = _functionImports.Place(request, runtimeImports.Length + interop.Imports.Length);
        var definitions = _definitionOrder.Order(request, methodEmissions);
        var stackTraceMethods = _stackTraceFrames.Plan(request, definitions);
        var functions = new DefinedFunctions(
            definitions,
            request.DefinesThrowFunction,
            calledIntrinsics.Contains(RuntimeIntrinsic.ExceptionDispatchPreserved),
            _delegateInvokes.Find(request),
            _sharedDispatches.Plan(request.DispatchCallSites.Values))
        {
            VerifiesProofs = request.VerifyProofs,
        };
        var allocation = _functionIndices.Allocate(imports, functions);
        var plan = new WasmModulePlan(
            selection,
            finalization,
            runtimeImports,
            definitions.Methods,
            definitions.ConstructedMethods,
            stackTraceMethods,
            functions.DelegateInvokes,
            allocation.Indices,
            _conversions.Bind(interop, request, allocation.Indices))
        {
            StaticInitializerFunctionBase = allocation.EndIndex,
            SharedVirtualDispatches = functions.SharedVirtualDispatches,
            NativeImports = imports.NativeImports,
            NativeCallbacks = imports.NativeCallbacks,
        };
        _invariants.Validate(request, methodEmissions, plan);
        return plan;
    }
}
