// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

internal static class WasmRuntimeImports
{
    public static RuntimeImportCatalog CreateCatalog() => new(CreateBindings());

    public static WasmFunctionImport[] CreateHostInteropStringResultImports() =>
    [
        new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.HostInteropStringLength,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4)),
        new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.HostInteropCopyStringUtf16,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.ManagedReference)),
    ];

    public static WasmFunctionImport[] CreateHostInteropHandleImports() =>
    [
        new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.HostInteropReleaseHandle,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4)),
    ];

    public static WasmFunctionImport[] CreateHostInteropSubscriptionImports() =>
    [
        new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.HostInteropReleaseSubscription,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4)),
    ];

    private static RuntimeImportBinding[] CreateBindings() =>
    [
        .. CreateCoreBindings(),
        new(RuntimeImportSymbol.ManagedTerminalExceptionReport, new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.RuntimeReportTerminalException,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.I4,
                CliValueKind.NativeInt,
                CliValueKind.I4,
                CliValueKind.NativeInt,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ManagedTerminalExceptionRaise, new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.RuntimeRaiseTerminalException,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.StackTraceFrameEnter, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeStackTraceFrameEnter,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.StackTraceFrameLocation, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeStackTraceFrameLocation,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.StackTraceFrameLeave, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeStackTraceFrameLeave,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.StackTraceInitialize, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeStackTraceInitialize,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.StackTraceRegisterSymbol, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeStackTraceRegisterSymbol,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.I4,
                CliValueKind.NativeInt,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ManagedExceptionCapture, new WasmFunctionImport(
            RuntimeAbi.HostModule,
            RuntimeAbi.RuntimeCaptureManagedException,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4,
                CliValueKind.NativeInt, CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4))),
        new(RuntimeImportSymbol.EphemeronHandleCreate, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleCreate,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.EphemeronHandleGetKey, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleGetKey,
            WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.I4))),
        new(RuntimeImportSymbol.EphemeronHandleGetValue, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleGetValue,
            WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.I4))),
        new(RuntimeImportSymbol.EphemeronHandleSetTargetToNull, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleSetTargetToNull,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.EphemeronHandleSetValue, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleSetValue,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.EphemeronHandleRelease, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEphemeronHandleRelease,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.SuppressFinalize, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeSuppressFinalize,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.ReRegisterForFinalize, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeReRegisterForFinalize,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.FinalizerSafepoint, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFinalizerSafepoint,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.GcWaitForPendingFinalizers, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeGcWaitForPendingFinalizers,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.InitializeFinalization, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeInitializeFinalization,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.AllocateFinalizable, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateFinalizable,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.RandomSeed, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRandomSeed,
            WasmFunctionType.Create(CliValueKind.I8))),
        new(RuntimeImportSymbol.RegisterTypeObjects, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRegisterTypeObjects,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.TypeObjectCache, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeTypeObjectCache,
            WasmFunctionType.Create(CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.ObjectContainsReferences, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeObjectContainsReferences,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.ArraySetValue, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeArraySetValue,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4,
                CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.ReportUnhandledException, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeReportUnhandledException,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.ObjectClone, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeObjectClone,
            WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.AllocateObject, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateObject,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
                CliValueKind.I4))),
        // The run that compiled code bumps inline, and its slot size. Neither collects.
        new(RuntimeImportSymbol.AllocationRun, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocationRun,
            WasmFunctionType.Create(
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocationSlot, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocationSlot,
            WasmFunctionType.Create(CliValueKind.ManagedAddress, CliValueKind.ManagedAddress))),
        // Whether the collector keeps runs at all; a constant once inlined.
        new(RuntimeImportSymbol.AllocationRunsEnabled, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocationRunsEnabled,
            WasmFunctionType.Create(CliValueKind.I4))),
        // The inline bump's fallback, which refills the run and can collect.
        new(RuntimeImportSymbol.AllocateObjectFallback, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateObjectFallback,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        // A short string's slot from a run, or null: it never collects.
        new(RuntimeImportSymbol.AllocateStringFromRun, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateStringFromRun,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        // What it falls back to, which can.
        new(RuntimeImportSymbol.AllocateStringFallback, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateStringFallback,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.TypeIsAssignable, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeTypeIsAssignable,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocateUninitializedValueArray, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateUninitializedValueArray,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4))),
        // A landing pad that restores from marks reads them into locals: the root and value arenas' cursors (the value
        // list follows from its arena's cursor) and the stack-trace depth.
        new(RuntimeImportSymbol.FrameMarkRoot, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFrameMarkRoot,
            WasmFunctionType.Create(CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.FrameMarkValueCursor, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFrameMarkValueCursor,
            WasmFunctionType.Create(CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.FrameMarkStackTrace, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFrameMarkStackTrace,
            WasmFunctionType.Create(CliValueKind.I4))),
        // A landing pad's restore from marks: the root and value arenas' cursors and the stack-trace depth (-1 when the
        // program records none).
        new(RuntimeImportSymbol.FrameMarksRewind, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFrameMarksRewind,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        // A landing pad's restore from the method's own value frame: the root arena's cursor, the frame and its size,
        // and the stack-trace depth (-1 when the program records none).
        new(RuntimeImportSymbol.FramesUnwind, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeFramesUnwind,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        // A landing pad's one-slot root frame for the exception in flight, entered and holding it; and its leave.
        new(RuntimeImportSymbol.ExceptionCellEnter, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionCellEnter,
            WasmFunctionType.Create(CliValueKind.ManagedAddress, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.ExceptionCellLeave, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionCellLeave,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        // A catch without filters registers its frame only while a frame with filters is registered; otherwise its
        // landing pad selects its own clause.
        new(RuntimeImportSymbol.ExceptionFilterFramesLive, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFilterFramesLive,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.ExceptionCatchSelect, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionCatchSelect,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.RecordReferenceWrite, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRecordReferenceWrite,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.RecordReferenceWrites, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRecordReferenceWrites,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.GcObjectGeneration, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeGcObjectGeneration,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.CollectWhenIdle, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeCollectWhenIdle,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.CollectWhenQuiet, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeCollectWhenQuiet,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.GcCollectYoung, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeGcCollectYoung,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.RegisterSharedArrays, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRegisterSharedArrays,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        // is_assignable, array_copy and array_set_value for a program that allocates shared arrays.
        new(RuntimeImportSymbol.IsAssignableShared, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeIsAssignableShared,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayCopyShared, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayCopyShared,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ArraySetValueShared, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeArraySetValueShared,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4,
                CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.ReportDispatchMiss, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeReportDispatchMiss,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.StartupSnapshotBegin, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeStartupSnapshotBegin,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.StartupSnapshotResume, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeStartupSnapshotResume,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.CheckedAccess, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeCheckedAccess,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.StackTraceRenameSymbol, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeStackTraceRenameSymbol,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4))),
        new(RuntimeImportSymbol.ExtendTypes, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeExtendTypes,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.IsInitialized, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeIsInitialized,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.StartupSnapshotWaiting, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeStartupSnapshotWaiting,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.FinalizersWaiting, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeFinalizersWaiting,
            WasmFunctionType.Create(CliValueKind.I4))),
        new(RuntimeImportSymbol.TypeSharesNumber, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeTypeSharesNumber,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4))),
        new(RuntimeImportSymbol.ReportUnobservedTaskException, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule, RuntimeAbi.RuntimeReportUnobservedTaskException,
            WasmFunctionType.Create(CliValueKind.Void)))
    ];

    // What every program imports. An import that a program can lack is not here but in CreateBindings, after these: code
    // that resolves one of these without the program's selection relies on its index.
    private static RuntimeImportBinding[] CreateCoreBindings() =>
    [
        new(RuntimeImportSymbol.Initialize, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeInitialize,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.Allocate, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocate,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.Collect, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeCollect,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.RegisterTypes, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRegisterTypes,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.RegisterStaticRoots, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRegisterStaticRoots,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.RootFrameEnter, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRootFrameEnter,
            WasmFunctionType.Create(CliValueKind.ManagedAddress, CliValueKind.I4))),
        new(RuntimeImportSymbol.RootFrameLeave, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeRootFrameLeave,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.ValueFrameEnter, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeValueFrameEnter,
            WasmFunctionType.Create(
                CliValueKind.ManagedAddress,
                CliValueKind.NativeInt))),
        // A frame that holds references passes its map: the word count and the
        // first word, one bit a reference-sized word of the frame.
        new(RuntimeImportSymbol.ValueFrameEnterMapped, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeValueFrameEnterMapped,
            WasmFunctionType.Create(
                CliValueKind.ManagedAddress,
                CliValueKind.NativeInt,
                CliValueKind.I4,
                CliValueKind.I8))),
        new(RuntimeImportSymbol.ValueFrameLeave, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeValueFrameLeave,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.ValueFrameLeaveMapped, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeValueFrameLeaveMapped,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.BeginThrow, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeBeginThrow,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.BeginRethrow, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeBeginRethrow,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.AllocateReferenceArray, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateReferenceArray,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocateString, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateString,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.IsAssignable, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeIsAssignable,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.EndCatch, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeEndCatch,
            WasmFunctionType.Create(CliValueKind.Void))),
        new(RuntimeImportSymbol.ExceptionFrameEnter, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFrameEnter,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedAddress,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ExceptionFrameLeave, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFrameLeave,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.ExceptionFrameUnwind, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFrameUnwind,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
        new(RuntimeImportSymbol.ExceptionFrameTargetClause, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFrameTargetClause,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4))),
        new(RuntimeImportSymbol.TypeBaseId, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeTypeBaseId,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocateValueArray, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateValueArray,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocateRectangularArray, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateRectangularArray,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.ManagedAddress,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.AllocateBoundedRectangularArray, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeAllocateBoundedRectangularArray,
            WasmFunctionType.Create(CliValueKind.ManagedReference,
                CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.I4,
                CliValueKind.I4, CliValueKind.I4, CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayRank, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayRank,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.ArrayGetLength, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayGetLength,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayGetLowerBound, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayGetLowerBound,
            WasmFunctionType.Create(CliValueKind.I4,
                CliValueKind.ManagedReference, CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayGetValue, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayGetValue,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
                CliValueKind.I4, CliValueKind.I4, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.ArrayCopy, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayCopy,
            WasmFunctionType.Create(
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayClear, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayClear,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ArrayClone, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeArrayClone,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.ExceptionFrameSetEnvironment, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeExceptionFrameSetEnvironment,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.I4,
                CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.GetTypeObject, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeGetTypeObject,
            WasmFunctionType.Create(
                CliValueKind.ManagedReference,
                CliValueKind.I4,
                CliValueKind.I4))),
        new(RuntimeImportSymbol.HandleNew, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeHandleNew,
            WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference))),
        new(RuntimeImportSymbol.HandleGet, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeHandleGet,
            WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.I4))),
            new(RuntimeImportSymbol.HandleRelease, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeHandleRelease,
                WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
            new(RuntimeImportSymbol.WeakHandleCreate, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeWeakHandleCreate,
                WasmFunctionType.Create(
                    CliValueKind.I4,
                CliValueKind.ManagedReference,
                CliValueKind.I4))),
            new(RuntimeImportSymbol.WeakHandleGet, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeWeakHandleGet,
                WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.I4))),
            new(RuntimeImportSymbol.WeakHandleSet, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeWeakHandleSet,
                WasmFunctionType.Create(
                    CliValueKind.Void,
                    CliValueKind.I4,
                    CliValueKind.ManagedReference))),
            new(RuntimeImportSymbol.WeakHandleRelease, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeWeakHandleRelease,
                WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
            new(RuntimeImportSymbol.GcHandleCreate, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcHandleCreate,
                WasmFunctionType.Create(
                    CliValueKind.I4,
                    CliValueKind.ManagedReference,
                    CliValueKind.I4))),
            new(RuntimeImportSymbol.GcHandleGet, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcHandleGet,
                WasmFunctionType.Create(CliValueKind.ManagedReference, CliValueKind.I4))),
            new(RuntimeImportSymbol.GcHandleAddress, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcHandleAddress,
                WasmFunctionType.Create(CliValueKind.ManagedAddress, CliValueKind.I4))),
            new(RuntimeImportSymbol.GcHandleSet, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcHandleSet,
                WasmFunctionType.Create(
                    CliValueKind.Void,
                    CliValueKind.I4,
                    CliValueKind.ManagedReference))),
            new(RuntimeImportSymbol.GcHandleRelease, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcHandleRelease,
                WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4))),
            new(RuntimeImportSymbol.GcGetMetric, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcGetMetric,
                WasmFunctionType.Create(CliValueKind.I8, CliValueKind.I4))),
            new(RuntimeImportSymbol.GcMetricIsSupported, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeGcMetricIsSupported,
                WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4))),
            new(RuntimeImportSymbol.ObjectIdentityHash, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeObjectIdentityHash,
                WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference))),
            new(RuntimeImportSymbol.BoxedValueClone, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeBoxedValueClone,
                WasmFunctionType.Create(
                    CliValueKind.ManagedReference,
                    CliValueKind.ManagedReference))),
            new(RuntimeImportSymbol.RuntimeHelpersEquals, new WasmFunctionImport(
                RuntimeAbi.RuntimeModule,
                RuntimeAbi.RuntimeHelpersEquals,
                WasmFunctionType.Create(
                    CliValueKind.I4,
                    CliValueKind.ManagedReference,
                    CliValueKind.ManagedReference))),
            new(RuntimeImportSymbol.NativeAlloc, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeAlloc,
            WasmFunctionType.Create(CliValueKind.NativeInt, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.NativeRealloc, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeRealloc,
            WasmFunctionType.Create(
                CliValueKind.NativeInt,
                CliValueKind.NativeInt,
                CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.NativeFree, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeFree,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.NativeAlignedAlloc, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeAlignedAlloc,
            WasmFunctionType.Create(
                CliValueKind.NativeInt,
                CliValueKind.NativeInt,
                CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.NativeAlignedRealloc, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeAlignedRealloc,
            WasmFunctionType.Create(
                CliValueKind.NativeInt,
                CliValueKind.NativeInt,
                CliValueKind.NativeInt,
                CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.NativeAlignedFree, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeNativeAlignedFree,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.NativeInt))),
        new(RuntimeImportSymbol.ComponentReallocate, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeComponentReallocate,
            WasmFunctionType.Create(
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress,
                CliValueKind.ManagedAddress))),
        new(RuntimeImportSymbol.ComponentFree, new WasmFunctionImport(
            RuntimeAbi.RuntimeModule,
            RuntimeAbi.RuntimeComponentFree,
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.ManagedAddress))),
    ];
}
