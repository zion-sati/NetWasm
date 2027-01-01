// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Assembles a module that any engine runs on its own: it imports only the functions the program declares, defines and exports
// its memory, and exports the program's entry points.
internal sealed class BarebonesModuleEmitter(
    IMethodRepository methods,
    ISymbolFormatter symbols,
    ITargetLayout layouts,
    IFunctionIndexResolverFactory functionIndexResolvers,
    IModuleImportCollector imports,
    INativePointerFunctionAppender nativePointers,
    IManagedDefinitionSetAppender managedDefinitions,
    IConstructedMethodSetAppender constructedMethods,
    ISharedVirtualDispatchFunctionAppender sharedDispatches,
    IStaticInitializerFunctionAppender staticInitializers,
    INativeCallbackFunctionAppender exportedMethods,
    IFunctionTablePlanner table,
    IStartFunctionAppender start,
    IBarebonesMemoryPlanner memory,
    IWasmModuleEmissionResultBuilder results) : IWasmModuleEmitter
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IFunctionIndexResolverFactory _functionIndexResolvers =
        functionIndexResolvers ?? throw new ArgumentNullException(nameof(functionIndexResolvers));
    private readonly IModuleImportCollector _imports = imports ?? throw new ArgumentNullException(nameof(imports));
    private readonly INativePointerFunctionAppender _nativePointers =
        nativePointers ?? throw new ArgumentNullException(nameof(nativePointers));
    private readonly IManagedDefinitionSetAppender _managedDefinitions =
        managedDefinitions ?? throw new ArgumentNullException(nameof(managedDefinitions));
    private readonly IConstructedMethodSetAppender _constructedMethods =
        constructedMethods ?? throw new ArgumentNullException(nameof(constructedMethods));
    private readonly ISharedVirtualDispatchFunctionAppender _sharedDispatches =
        sharedDispatches ?? throw new ArgumentNullException(nameof(sharedDispatches));
    private readonly IStaticInitializerFunctionAppender _staticInitializers =
        staticInitializers ?? throw new ArgumentNullException(nameof(staticInitializers));
    private readonly INativeCallbackFunctionAppender _exportedMethods =
        exportedMethods ?? throw new ArgumentNullException(nameof(exportedMethods));
    private readonly IFunctionTablePlanner _table = table ?? throw new ArgumentNullException(nameof(table));
    private readonly IStartFunctionAppender _start = start ?? throw new ArgumentNullException(nameof(start));
    private readonly IBarebonesMemoryPlanner _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly IWasmModuleEmissionResultBuilder _results = results ?? throw new ArgumentNullException(nameof(results));

    public WasmModuleEmissionResult Emit(WasmModuleTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var request = target.Request;
        var plan = target.Plan;
        var data = target.ModuleData;
        var indices = _functionIndexResolvers.Create(_methods, _symbols, plan.FunctionIndices);
        var trampolines = plan.NativeImports.CallSites.Trampolines;
        // The module defines the functions behind native pointers itself, in the places the plan gave their imports.
        var nativeImports = plan.NativeImports with { CallSites = NativeCallSitePlan.Empty };
        var functionImports = _imports.Collect(new(
            request, plan.RuntimeImports, plan.InteropImports.Imports, _layouts.Target.Target, target.HostCallbacks)
        {
            NativeImports = nativeImports,
        });

        // In the order the plan numbered them.
        var functions = new List<WasmFunctionDefinition>();
        var emissions = new List<ManagedMethodEmissionRecord>();
        var filters = new Dictionary<string, FilterEnvironmentLayout>(StringComparer.Ordinal);
        _nativePointers.Append(functions, plan.NativeCallbacks, trampolines);
        _managedDefinitions.Append(functions, filters, emissions, plan.OrderedMethods, request.Methods, request.RootMaps,
            target.Instructions, indices);
        _constructedMethods.Append(functions, filters, emissions, plan.OrderedConstructedMethods, request.MethodInstances,
            request.ConstructedMethods, request.ConstructedRootMaps, target.Instructions, indices);
        _sharedDispatches.Append(
            functions, plan.SharedVirtualDispatches, target.Instructions.StaticInitializerGuards, indices);
        _staticInitializers.Append(functions, data.StaticInitializerFunctions);
        var entryPoints = new SortedDictionary<string, int>(StringComparer.Ordinal);
        _exportedMethods.Append(functions, functionImports.Length, entryPoints, plan.NativeCallbacks, data,
            plan.RuntimeImportSelection, indices, new List<ManagedBoundaryPlanEntry>());
        // A method the program only takes the address of has no name for the host.
        var named = plan.NativeCallbacks.Methods.Where(static method => method.IsNamed)
            .Select(static method => method.ThunkExportName).ToHashSet(StringComparer.Ordinal);
        // A library the program links brings the memory, the stack and the table, which the two share.
        var linksLibrary = nativeImports.Methods.Any(static import => !import.Abi.Import.HasWasmImportLinkage);
        var table = _table.Plan(plan.NativeCallbacks, trampolines, entryPoints);
        var startFunction = _start.Append(
            functions, functionImports.Length, request.ModuleInitializers, data.StaticInitializerGuards);

        return _results.Build(new(
            new WasmModuleBuildRequest(
                functionImports,
                linksLibrary ? RuntimeAbi.RuntimeModule : string.Empty,
                "memory",
                functions,
                [
                    new("memory", 0, WasmExportKind.Memory),
                    .. entryPoints.Where(entryPoint => named.Contains(entryPoint.Key))
                        .Select(static entryPoint => new WasmExport(entryPoint.Key, entryPoint.Value)),
                ],
                // The memory starts zeroed.
                [.. data.DataSegments.Where(static segment => segment.Data.Any(static value => value != 0))],
                request.BarebonesExceptions,
                _layouts.Target.Target)
            {
                Table = table,
                SharedStorage = linksLibrary
                    ? new(RuntimeAbi.RuntimeModule, NativeLibraryExports.StackPointer, NativeLibraryExports.FunctionTable)
                    : null,
                DefinedMemory = linksLibrary ? null : _memory.Plan(functions, data.StaticDataEnd),
                StartFunction = startFunction,
            },
            data.StaticDataEnd,
            emissions,
            [],
            ImmutableArray<string>.Empty)
        {
            NativeImports = nativeImports,
            BuildId = target.BuildId,
            FunctionIndices = plan.FunctionIndices,
        }) with
        {
            FunctionTableSize = table?.Size ?? 1,
            BarebonesExceptions = request.BarebonesExceptions,
        };
    }
}
