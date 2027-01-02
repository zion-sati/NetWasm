// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission;

internal enum RuntimeImportSymbol
{
    Initialize,
    Allocate,
    Collect,
    RegisterTypes,
    RegisterStaticRoots,
    RootFrameEnter,
    RootFrameLeave,
    ValueFrameEnter,
    ValueFrameEnterMapped,
    ValueFrameLeave,
    ValueFrameLeaveMapped,
    BeginThrow,
    BeginRethrow,
    AllocateReferenceArray,
    AllocateString,
    IsAssignable,
    EndCatch,
    ExceptionFrameEnter,
    ExceptionFrameLeave,
    ExceptionFrameUnwind,
    ExceptionFrameTargetClause,
    TypeBaseId,
    AllocateValueArray,
    AllocateRectangularArray,
    AllocateBoundedRectangularArray,
    ArrayRank,
    ArrayGetLength,
    ArrayGetLowerBound,
    ArrayGetValue,
    ArrayCopy,
    ArrayClear,
    ArrayClone,
    ExceptionFrameSetEnvironment,
    GetTypeObject,
    HandleNew,
    HandleGet,
    HandleRelease,
    WeakHandleCreate,
    WeakHandleGet,
    WeakHandleSet,
    WeakHandleRelease,
    GcHandleCreate,
    GcHandleGet,
    GcHandleAddress,
    GcHandleSet,
    GcHandleRelease,
    GcGetMetric,
    GcMetricIsSupported,
    ObjectIdentityHash,
    BoxedValueClone,
    RuntimeHelpersEquals,
    NativeAlloc,
    NativeRealloc,
    NativeFree,
    NativeAlignedAlloc,
    NativeAlignedRealloc,
    NativeAlignedFree,
    ComponentReallocate,
    ComponentFree,
    ManagedTerminalExceptionReport,
    ManagedTerminalExceptionRaise,
    StackTraceFrameEnter,
    StackTraceFrameLocation,
    StackTraceFrameLeave,
    StackTraceInitialize,
    StackTraceRegisterSymbol,
    ManagedExceptionCapture,
    EphemeronHandleCreate,
    EphemeronHandleGetKey,
    EphemeronHandleGetValue,
    EphemeronHandleSetTargetToNull,
    EphemeronHandleSetValue,
    EphemeronHandleRelease,
    SuppressFinalize,
    ReRegisterForFinalize,
    FinalizerSafepoint,
    GcWaitForPendingFinalizers,
    InitializeFinalization,
    AllocateFinalizable,
    RandomSeed,
    RegisterTypeObjects,
    TypeObjectCache,
    ObjectContainsReferences,
    ArraySetValue,
    ReportUnhandledException,
    ObjectClone,
    AllocateObject,
    AllocationRun,
    AllocationSlot,
    AllocationRunsEnabled,
    AllocateObjectFallback,
    AllocateStringFromRun,
    AllocateStringFallback,
    TypeIsAssignable,
    AllocateUninitializedValueArray,
    FrameMarkRoot,
    FrameMarkValueCursor,
    FrameMarkStackTrace,
    FrameMarksRewind,
    FramesUnwind,
    ExceptionCellEnter,
    ExceptionCellLeave,
    ExceptionFilterFramesLive,
    ExceptionCatchSelect,
    RecordReferenceWrite,
    RecordReferenceWrites,
    GcObjectGeneration,
    CollectWhenIdle,
    CollectWhenQuiet,
    GcCollectYoung,
    RegisterSharedArrays,
    IsAssignableShared,
    ArrayCopyShared,
    ArraySetValueShared,
    ReportDispatchMiss,
    StartupSnapshotBegin,
    StartupSnapshotResume,
    CheckedAccess,
    StackTraceRenameSymbol,
    ExtendTypes,
    IsInitialized,
    StartupSnapshotWaiting,
    FinalizersWaiting,
    TypeSharesNumber,
    ReportUnobservedTaskException,
}

internal readonly record struct RuntimeImportBinding(
    RuntimeImportSymbol Symbol,
    WasmFunctionImport Import);

internal sealed class RuntimeImportCatalog : IRuntimeImportResolver
{
    private readonly ImmutableArray<RuntimeImportBinding> _bindings;
    private readonly ImmutableDictionary<RuntimeImportSymbol, int> _indices;

    public RuntimeImportCatalog(IEnumerable<RuntimeImportBinding> bindings)
    {
        var orderedBindings = bindings.ToImmutableArray();
        var indices = ImmutableDictionary.CreateBuilder<RuntimeImportSymbol, int>();

        for (var index = 0; index < orderedBindings.Length; index++)
        {
            if (!indices.TryAdd(orderedBindings[index].Symbol, index))
            {
                throw new InvalidOperationException(
                    $"runtime import '{orderedBindings[index].Symbol}' is registered more than once");
            }
        }

        var symbols = Enum.GetValues<RuntimeImportSymbol>();
        var missing = symbols.Where(symbol => !indices.ContainsKey(symbol)).ToArray();
        if (missing.Length != 0)
        {
            throw new InvalidOperationException(
                $"runtime import catalog is missing: {string.Join(", ", missing)}");
        }

        _bindings = orderedBindings;
        Imports = [.. orderedBindings.Select(binding => binding.Import)];
        _indices = indices.ToImmutable();
    }

    public ImmutableArray<WasmFunctionImport> Imports { get; }

    public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) =>
        Resolve(DefaultSelection(profile));

    public ImmutableArray<WasmFunctionImport> Resolve(RuntimeImportSelection selection) =>
        _bindings
            .Where(binding => selection.Includes(binding.Symbol))
            .Select(static binding => binding.Import)
            .ToImmutableArray();

    public int Resolve(RuntimeImportSymbol symbol) => _indices[symbol];

    public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile)
        => Resolve(symbol, DefaultSelection(profile));

    public int Resolve(RuntimeImportSymbol symbol, RuntimeImportSelection selection)
    {
        var index = 0;
        foreach (var binding in _bindings)
        {
            if (!selection.Includes(binding.Symbol))
            {
                continue;
            }

            if (binding.Symbol == symbol)
            {
                return index;
            }

            index++;
        }

        throw new InvalidOperationException($"Runtime import '{symbol}' is unavailable for the selected module profile.");
    }

    private static RuntimeImportSelection DefaultSelection(WasmModuleProfile profile) =>
        new(
            profile,
            profile == WasmModuleProfile.CoreApplication,
            IncludeFinalization: true,
            IncludeRandomSeed: true,
            IncludeArraySetValue: true,
            IncludeUnhandledExceptionHint: true,
            IncludeObjectClone: true,
            IncludeUninitializedArrays: true,
            IncludeSharedArrays: true,
            IncludeDispatchMissReport: true,
            IncludeStartupSnapshot: true,
            IncludeCheckedAccess: true,
            IncludeStackTraceRenaming: true,
            IncludeTypeExtension: true,
            IncludeUnobservedTaskReport: true,
            IncludeEntryTests: true);
}
