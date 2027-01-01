// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.ModuleEncoding;

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission;

internal sealed class WasmModuleEmitter(
    IMethodRepository methods,
    ISymbolFormatter symbols,
    ITargetLayout layouts,
    IManagedDefinitionSetAppender managedDefinitions,
    IConstructedMethodSetAppender constructedMethods,
    IManagedThrowFunctionAppender managedThrowFunctions,
    IRuledOutThrowFunctionAppender ruledOutThrowFunctions,
    IDelegateFunctionAppender delegateFunctions,
    IKeptDelegateTargetTypeReader keptDelegateTargets,
    ISharedVirtualDispatchFunctionAppender sharedVirtualDispatches,
    IJSImportForwarderFunctionAppender jsImportForwarders,
    INativeCallbackFunctionAppender nativeCallbacks,
    IHostCallbackSetAppender hostCallbacks,
    IAsyncJSImportSetAppender asyncJSImportFunctions,
    IFilterFunctionSetAppender filterFunctions,
    IRuntimeFunctionAppender runtimeFunctions,
    GeneratedFunctions.Startup.IStartupPreflightMethodSelector startupMethods,
    IRequestedExportSetAppender requestedExports,
    IComponentFunctionAppender componentFunctions,
    IFunctionIndexResolverFactory functionIndexResolvers,
    IModuleExportCollector moduleExports,
    IModuleExportValidator moduleExportValidator,
    IModuleImportCollector moduleImports,
    IEntryPointValidator entryPoints,
    IManagedBoundaryPlanValidator boundaryPlans,
    IWasmModuleEmissionResultBuilder results,
    IStaticInitializerFunctionAppender staticInitializers,
    IRuntimeInitializerFunctionAppender runtimeInitializer,
    IStartupSnapshotExportAppender startupSnapshots,
    ICompiledUnitSymbolBinder unitSymbols,
    ICompiledUnitPublisher units,
    ImplicitThrows.IImplicitThrowFolder implicitThrows,
    Outlining.IWasmFunctionOutliner outliner,
    Outlining.IWasmOutlineRegionSelectorProvider outlineSelectors,
    IRequestedExportMethodSelector exportMethods,
    CheckedAccesses.IMemoryAccessInstrumenter checkedAccesses,
    IRuntimeImportResolver runtimeImports,
    UnusedImports.IUnusedRuntimeImportReplacer unusedImports,
    IModulePartsReader parts) : IWasmModuleEmitter
{
    private readonly ImplicitThrows.IImplicitThrowFolder _implicitThrows = implicitThrows;
    private readonly Outlining.IWasmFunctionOutliner _outliner = outliner;
    private readonly CheckedAccesses.IMemoryAccessInstrumenter _checkedAccesses = checkedAccesses;
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports;
    private readonly Outlining.IWasmOutlineRegionSelectorProvider _outlineSelectors = outlineSelectors;
    private readonly IRequestedExportMethodSelector _exportMethods =
        exportMethods ?? throw new ArgumentNullException(nameof(exportMethods));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISymbolFormatter _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITargetLayout _layouts =
        layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IFilterFunctionSetAppender _filterFunctions = filterFunctions;
    private readonly IManagedDefinitionSetAppender _managedDefinitions =
        managedDefinitions;
    private readonly IConstructedMethodSetAppender _constructedMethods =
        constructedMethods;
    private readonly IRuledOutThrowFunctionAppender _ruledOutThrowFunctions = ruledOutThrowFunctions ??
        throw new ArgumentNullException(nameof(ruledOutThrowFunctions));
    private readonly UnusedImports.IUnusedRuntimeImportReplacer _unusedImports =
        unusedImports ?? throw new ArgumentNullException(nameof(unusedImports));
    private readonly IModulePartsReader _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly IManagedThrowFunctionAppender _managedThrowFunctions =
        managedThrowFunctions;
    private readonly IDelegateFunctionAppender _delegateFunctions = delegateFunctions;
    private readonly IKeptDelegateTargetTypeReader _keptDelegateTargets = keptDelegateTargets;
    private readonly INativeCallbackFunctionAppender _nativeCallbacks = nativeCallbacks;
    private readonly IHostCallbackSetAppender _hostCallbacks = hostCallbacks;
    private readonly IAsyncJSImportSetAppender _asyncJSImportFunctions =
        asyncJSImportFunctions;
    private readonly IRuntimeFunctionAppender _runtimeFunctions = runtimeFunctions;
    private readonly GeneratedFunctions.Startup.IStartupPreflightMethodSelector _startupMethods =
        startupMethods;
    private readonly IRequestedExportSetAppender _requestedExports = requestedExports;
    private readonly IComponentFunctionAppender _componentFunctions = componentFunctions;
    private readonly IFunctionIndexResolverFactory _functionIndexResolvers =
        functionIndexResolvers;
    private readonly IModuleExportCollector _moduleExports = moduleExports;
    private readonly IModuleExportValidator _moduleExportValidator =
        moduleExportValidator;
    private readonly IModuleImportCollector _moduleImports = moduleImports;
    private readonly IEntryPointValidator _entryPoints = entryPoints;
    private readonly IManagedBoundaryPlanValidator _boundaryPlans = boundaryPlans;
    private readonly IWasmModuleEmissionResultBuilder _results = results;

    public WasmModuleEmissionResult Emit(WasmModuleTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var request = target.Request;
        var entryPoint = request.EntryPoint;
        var methods = request.Methods;
        var rootMaps = request.RootMaps;
        var requestedExports = request.RequestedExports;
        var selectedRequestedExports = _exportMethods.Select(
            requestedExports,
            request.MethodInstances);
        var constructedMethods =
            request.ConstructedMethods;
        var methodInstances =
            request.MethodInstances;
        var constructedRootMaps =
            request.ConstructedRootMaps;
        if (entryPoint is not null)
        {
            _entryPoints.Validate(entryPoint);
        }
        var plan = target.Plan;
        if (request.CompiledUnits is { } compiledUnits) compiledUnits.Target = target.Instructions;
        var functionIndices = _functionIndexResolvers.Create(
            _methods,
            _symbols,
            plan.FunctionIndices);
        var moduleData = target.ModuleData;
        var orderedMethods = plan.OrderedMethods;
        var orderedConstructedMethods = plan.OrderedConstructedMethods;
        var delegateInvokes = plan.DelegateInvokes;
        var delegateInvokeTarget = new DelegateInvokeTarget(
            request.DelegateBindings, target.Instructions.StaticInitializerGuards, request.InlineArrayData,
            request.InlineMulticastDispatch)
        {
            KeptTargetTypes = _keptDelegateTargets.Read(delegateInvokes, request.PatchReserve),
        };
        var imports = _moduleImports.Collect(new(
            request,
            plan.RuntimeImports,
            plan.InteropImports.Imports,
            _layouts.Target.Target,
            target.HostCallbacks)
        {
            NativeImports = plan.NativeImports,
            NativeCallbacks = plan.NativeCallbacks,
        });
        unitSymbols.Bind(plan, moduleData, imports, methods.Values.Concat(constructedMethods.Values));
        var functions = new List<WasmFunctionDefinition>(
            orderedMethods.Length + orderedConstructedMethods.Length + 1);
        var boundaryEntries = new List<ManagedBoundaryPlanEntry>();
        var managedMethodEmissions = new List<ManagedMethodEmissionRecord>(
            orderedMethods.Length + orderedConstructedMethods.Length);
        var filterEnvironments = new Dictionary<string, FilterEnvironmentLayout>(
            StringComparer.Ordinal);
        _managedDefinitions.Append(functions, filterEnvironments,
            managedMethodEmissions, orderedMethods, methods, rootMaps,
            target.Instructions, functionIndices);
        _constructedMethods.Append(functions, filterEnvironments,
            managedMethodEmissions, orderedConstructedMethods, methodInstances,
            constructedMethods, constructedRootMaps, target.Instructions,
            functionIndices);
        _managedThrowFunctions.Append(
            functions,
            plan.FunctionIndices.ManagedThrowFunctionIndex,
            plan.FunctionIndices.ManagedRethrowFunctionIndex,
            orderedMethods,
            functionIndices);
        _ruledOutThrowFunctions.Append(functions, plan.FunctionIndices);
        _delegateFunctions.Append(
            functions,
            delegateInvokes,
            delegateInvokeTarget,
            plan.FunctionIndices,
            functionIndices);
        sharedVirtualDispatches.Append(
            functions,
            plan.SharedVirtualDispatches,
            delegateInvokeTarget.StaticInitializerGuards,
            functionIndices);
        jsImportForwarders.Append(
            functions,
            imports.Length,
            plan.JSImportForwarders,
            target.Instructions,
            functionIndices);
        staticInitializers.Append(functions, moduleData.StaticInitializerFunctions);

        var nativeCallbackIndices = ImmutableDictionary.CreateBuilder<string, int>(
            StringComparer.Ordinal);
        _nativeCallbacks.Append(
            functions,
            imports.Length,
            nativeCallbackIndices,
            plan.NativeCallbacks,
            moduleData,
            plan.RuntimeImportSelection,
            functionIndices,
            boundaryEntries);

        var initialization = new RuntimeInitializationPlan(
            moduleData.StaticDataEnd,
            plan.StackTraceMethods,
            plan.RuntimeImportSelection)
        {
            TypeCapacity = request.TypeCapacity,
            NativeCallbackReadinessAddress =
                moduleData.NativeCallbackReadinessAddress,
            SidecarDescriptorAddress = moduleData.SidecarDescriptorAddress,
            SidecarSlotAddress = moduleData.SidecarSlotAddress,
            ModuleInitializers = [
                .. request.ModuleInitializers.Select(initializer =>
                {
                    var guard = moduleData.StaticInitializerGuards[
                        StaticInitializerGuard.KeyFor(initializer)];
                    return new ModuleInitializerCall(
                        guard.Address.Value,
                        guard.FunctionIndex.Value);
                })
            ],
        };
        initialization = runtimeInitializer.Append(functions, imports.Length, initialization);

        var callbackIndices = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        _hostCallbacks.Append(functions, imports.Length, callbackIndices,
            request, plan.FunctionIndices, initialization,
            plan.InteropImports, plan.RuntimeImportSelection, boundaryEntries);

        var asyncImportIndices = ImmutableDictionary.CreateBuilder<string, int>(
            StringComparer.Ordinal);
        _asyncJSImportFunctions.Append(functions, imports.Length, asyncImportIndices,
            request, functionIndices, plan.InteropImports, boundaryEntries);

        var filterIndices = ImmutableDictionary.CreateBuilder<int, int>();
        _filterFunctions.Append(functions, imports.Length, filterIndices,
            moduleData.FilterFunclets, filterEnvironments, target.Instructions,
            functionIndices, managedMethodEmissions);
        var plannedFilterIndices = filterIndices.ToImmutable();
        var asyncExportHelperIndices = ImmutableDictionary.CreateBuilder<string, int>(
            StringComparer.Ordinal);
        JavaScriptAsyncMethodBinding? entryPointAsyncBinding = null;
        if (entryPoint is not null)
        {
            request.JavaScriptAsyncBindings.TryGetValue(entryPoint.Key, out entryPointAsyncBinding);
        }
        var runtimeFunctions = _runtimeFunctions.Append(
            functions,
            imports.Length,
            moduleData.FilterFunclets,
            plannedFilterIndices,
            entryPoint,
            initialization,
            request.EntryPointProfile,
            plan.RuntimeImportSelection.IncludeFinalization,
            entryPointAsyncBinding,
            asyncExportHelperIndices,
            functionIndices,
            boundaryEntries,
            request.EntryPointArgumentFactory,
            request.RunsStartupPreflights
                ? _startupMethods.Select(request).Methods
                : [],
            request.EntryPointExit);
        var requestedExportIndices = ImmutableDictionary.CreateBuilder<string, int>(
            StringComparer.Ordinal);
        _requestedExports.Append(functions, imports.Length, requestedExportIndices,
            asyncExportHelperIndices, selectedRequestedExports,
            request.JavaScriptAsyncBindings, initialization,
            plan.RuntimeImportSelection.IncludeFinalization, request.ModuleProfile, functionIndices,
            plan.InteropImports, boundaryEntries);
        var exports = _moduleExports.Collect(
            request.EntryPointProfile,
            runtimeFunctions.EntryPointIndex,
            runtimeFunctions.FilterDispatcherIndex,
            runtimeFunctions.FinalizerDispatcherIndex,
            requestedExportIndices,
            callbackIndices,
            nativeCallbackIndices,
            asyncImportIndices,
            asyncExportHelperIndices).ToList();
        startupSnapshots.Append(exports, boundaryEntries, functions, imports.Length, initialization, _layouts.Target.Target);

        var componentRuntimeFeatures = _componentFunctions.Append(
            functions,
            exports,
            boundaryEntries,
            request,
            _layouts.Target.Target,
            initialization,
            imports.Length,
            requestedExportIndices);
        var runtimeFeatures = componentRuntimeFeatures;
        if (plan.RuntimeImportSelection.IncludeEphemeronHandles)
        {
            runtimeFeatures = [.. componentRuntimeFeatures
                .Append(NetWasmRuntimeFeatureIds.EphemeronHandles)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeFinalization)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.Finalization)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeWeakHandles)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.WeakHandles)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeObjectClone)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.ObjectClone)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeRandomSeed)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.RandomSeed)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeArraySetValue)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.ArraySetValue)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeObjectClone)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.ObjectClone)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeSharedArrays)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.SharedArrays)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeUninitializedArrays)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.UninitializedArrays)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeReferenceWriteBarrier)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.ReferenceWriteBarrier)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeObjectGeneration)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.ObjectGeneration)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeYoungCollection)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.YoungCollection)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeStartupSnapshot)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.StartupSnapshot)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeTypeExtension)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.TypeExtension)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeStackTrace)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.StackTrace)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeStackTraceRenaming)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.StackTraceRenaming)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeDispatchMissReport)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.DispatchMissReport)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeUnhandledExceptionHint)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.UnhandledExceptionReport)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (plan.RuntimeImportSelection.IncludeUnobservedTaskReport)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.UnobservedTaskReport)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }
        if (request.StructuredDiagnostics)
        {
            runtimeFeatures = [.. runtimeFeatures
                .Append(NetWasmRuntimeFeatureIds.StructuredCommandDiagnostics)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)];
        }

        // The regions' functions follow every other function, so they move no index. Before the fold, which takes each
        // failed check for a throw of its own: a region's checks fold in the region's function.
        if (request.OutlineSuspendPaths && _outlineSelectors.Create(functions, imports.Length) is { } selector)
        {
            _outliner.Outline(functions, imports.Length, selector);
        }
        // Last, so that the kinds' throw functions follow every other function and move no index.
        if (request.FoldImplicitThrows)
        {
            _implicitThrows.Fold(functions, imports.Length, plan.FunctionIndices.ManagedThrowFunctionIndex);
        }
        // After every pass that writes code, so that it checks what the module really does.
        if (request.CheckAccesses)
        {
            _checkedAccesses.Instrument(functions, imports.Length,
                _runtimeImports.Resolve(RuntimeImportSymbol.CheckedAccess, plan.RuntimeImportSelection));
        }
        _moduleExportValidator.Validate(exports, nativeCallbackIndices);
        _boundaryPlans.Validate(functions, exports, imports.Length, boundaryEntries);
        // An edit may be the first to call any of them, so a hot-reload build keeps every import.
        var linked = request.PatchReserve == PatchReserve.None
            ? _unusedImports.Replace(imports, functions, exports)
            : new(imports, [NetWasmRuntimeFeatureIds.StrongHandles, NetWasmRuntimeFeatureIds.ValueFrames]);
        runtimeFeatures = [.. runtimeFeatures
            .Concat(linked.Features)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
        units.Publish();

        return _results.Build(new(
            new WasmModuleBuildRequest(
                linked.Imports,
                RuntimeAbi.RuntimeModule,
                "memory",
                functions,
                exports,
                moduleData.DataSegments,
                true,
                _layouts.Target.Target,
                !request.EmitStackTrace)
            {
                CallTypes = delegateInvokeTarget.KeptTargetTypes,
            },
            moduleData.StaticDataEnd,
            managedMethodEmissions,
            plan.StackTraceMethods.Symbols,
            runtimeFeatures)
        {
            NativeImports = plan.NativeImports,
            NativeCallbacks = plan.NativeCallbacks,
            BuildId = target.BuildId,
            FunctionIndices = plan.FunctionIndices,
            Parts = request.PatchReserve == PatchReserve.None ? null : _parts.Read(plan, moduleData, imports, functions),
        });
    }

}
