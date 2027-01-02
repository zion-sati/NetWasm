// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class EmissionRequestBuilder(
    IStackTraceSourceLocationReader sourceLocations,
    IEmissionPolicySelector policies,
    IBoundedArrayCreationFinder boundedArrays) : IEmissionRequestBuilder
{
    private readonly IStackTraceSourceLocationReader _sourceLocations =
        sourceLocations ?? throw new ArgumentNullException(nameof(sourceLocations));
    private readonly IEmissionPolicySelector _policies = policies ?? throw new ArgumentNullException(nameof(policies));
    private readonly IBoundedArrayCreationFinder _boundedArrays =
        boundedArrays ?? throw new ArgumentNullException(nameof(boundedArrays));

    public WasmEmissionRequest Build(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, ReachableProgram program,
        ManagedLayoutSnapshot layouts, CompilerOptions options, WasmMethodLoweringResult lowering, CompiledUnitState? units)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(lowering);
        var request = WasmEmissionRequest.Create(
            preparation.Entry.EntryPoint,
            lowering.Methods,
            program.RootMaps,
            // A type whose starting values the static data holds needs no run of its initializer and no check of it.
            [.. program.StaticInitializers.Where(initializer =>
                !layouts.StaticData.PreinitializedInitializers.Contains(initializer))],
            preparation.Exports.ToImmutableDictionary(
                export => export.Name,
                export => export.Method),
            lowering.ConstructedMethods,
            program.MethodInstances,
            program.ConstructedRootMaps,
            program.ConstructedStaticInitializers,
            program.DispatchCallSites,
            program.TypeTestSites,
            program.CallableMethods,
            program.DelegateTypes,
            program.JSImportMethods,
            program.WitImportMethods,
            program.HostCallbacks,
            preparation.ComponentContract,
            program.JavaScriptAsyncBindings,
            options.EmitStackTrace,
            options.WitPath is null
                ? WasmModuleProfile.CoreApplication
                : WasmModuleProfile.ComponentCoreModule,
            options.EntryPointKind == CompilerEntryPointKind.Library
                ? WasmEntryPointProfile.None
                : options.WitPath is null ||
            options.EntryPointKind == CompilerEntryPointKind.ManagedExecutable
                ? WasmEntryPointProfile.Process
                : WasmEntryPointProfile.Internal);
        var addressedNativeCallbacks = program.NativeCallbacks.Keys
            .ToImmutableHashSet(StringComparer.Ordinal);
        var nativeCallbacks = program.NativeCallbacks.Values
            .Concat(program.MethodInstances.Values.Where(method =>
                method.Definition.NativeCallback?.EntryPoint is not null))
            .DistinctBy(method => method.CanonicalName)
            .ToImmutableDictionary(
                method => method.CanonicalName,
                StringComparer.Ordinal);
        return _policies.Select(request with
        {
            ModuleInitializers = program.ModuleInitializers,
            JavaScriptConversions = program.JavaScriptConversions,
            ProducesJavaScriptErrors = program.ProducesJavaScriptErrors,
            ManagedCallSites = program.ManagedCallSites,
            DelegateBindings = program.DelegateBindings,
            ManagedByRefEffects = program.ManagedByRefEffects,
            ObjectArrayDelegateAdapters = program.ObjectArrayDelegateAdapters,
            MemberExecution = program.MemberExecution,
            SharedObjectDispatch = program.SharedObjectDispatch,
            SharedArrays = program.SharedArrays,
            ArrayStoreTests = program.ArrayStoreTests,
            NativeCallbacks = nativeCallbacks,
            AddressedNativeCallbacks = addressedNativeCallbacks,
            EntryPointArgumentFactory = preparation.EntryPointArgumentFactory,
            EntryPointExit = preparation.EntryPointExit,
            CollectManagedMethodMemoryMetrics = options.DiagnosticTracePath is not null,
            CompiledUnits = units,
            UseJavaScriptExportBoundary = preparation.World.JavaScriptHost,
            StructuredDiagnostics = options.StructuredDiagnostics,
            Barebones = preparation.World.Barebones,
            BarebonesExceptions = program.BarebonesExceptions,
            ReferenceWriteBarrier = options.Collector?.HasGenerations == true,
            // An edit may bring the program its first filter.
            ReachesFilters = !options.HotReloadAssemblies.IsEmpty || program.Methods.Values.Concat(program.ConstructedMethods.Values)
                .Any(static body => body.Facts.HasFilter),
            PreloadsTypeNames = options.HotReloadAssemblies.IsEmpty || options.EmitTypeNames,
            // An edit may bring the running program its first one.
            CreatesBoundedArrays = !options.HotReloadAssemblies.IsEmpty || _boundedArrays.Finds(program),
            SourceLocations = _sourceLocations.Read(metadata, options),
            RegisteredTypeCount = layouts.RegisteredTypeCount,
            Numbers = program.Numbers,
            TypeCapacity = layouts.TypeCapacity,
        }, preparation.OptimizationSettings);
    }
}
