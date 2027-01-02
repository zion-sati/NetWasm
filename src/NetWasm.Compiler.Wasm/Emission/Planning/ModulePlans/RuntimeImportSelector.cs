// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class RuntimeImportSelector : IRuntimeImportSelector
{
    private static readonly RuntimeIntrinsic[] EphemeronHandleIntrinsics =
    [
        RuntimeIntrinsic.EphemeronHandleCreate, RuntimeIntrinsic.EphemeronHandleGetKey, RuntimeIntrinsic.EphemeronHandleGetValue,
        RuntimeIntrinsic.EphemeronHandleSetTargetToNull, RuntimeIntrinsic.EphemeronHandleSetValue, RuntimeIntrinsic.EphemeronHandleRelease,
    ];

    private static readonly RuntimeIntrinsic[] WeakHandleIntrinsics =
    [
        RuntimeIntrinsic.WeakHandleCreate, RuntimeIntrinsic.WeakHandleGet, RuntimeIntrinsic.WeakHandleSet, RuntimeIntrinsic.WeakHandleRelease,
    ];

    // The WASI event loop's collection asks the runtime for both.
    private static readonly RuntimeIntrinsic[] EventLoopCollectionIntrinsics =
        [RuntimeIntrinsic.GcCollectWhenIdle, RuntimeIntrinsic.GcCollectWhenQuiet];

    public RuntimeImportSelection Select(
        WasmEmissionRequest request, FinalizationPlan finalization, IReadOnlySet<RuntimeIntrinsic> calledIntrinsics)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(finalization);
        ArgumentNullException.ThrowIfNull(calledIntrinsics);
        var hasJavaScriptHost =
            request.UseJavaScriptExportBoundary || request.ModuleProfile == WasmModuleProfile.CoreApplication;
        var hasInteropTerminalBoundary =
            !request.HostCallbacks.IsEmpty ||
            request.NativeCallbacks.Count != 0 ||
            hasJavaScriptHost && request.RequestedExports.Count != 0;
        var includeTerminalExceptionReporter =
            request.EntryPointProfile == WasmEntryPointProfile.Process &&
            request.StructuredDiagnostics ||
            hasInteropTerminalBoundary;
        // An edit may be the first to use any of them, and a program that runs gains no import.
        var takesEdits = request.PatchReserve != PatchReserve.None;
        var includeFinalization = takesEdits || finalization.RequiresRuntime;
        return new(
            request.ModuleProfile,
            includeTerminalExceptionReporter,
            request.EmitStackTrace,
            request.RequestedExports.Values.Any(request.JavaScriptAsyncBindings.ContainsKey),
            takesEdits || calledIntrinsics.Overlaps(EphemeronHandleIntrinsics),
            // Only the reporter's boundaries tell the host that the program ended: a module without one, such as a WIT
            // worker's, imports nothing its host must provide for terminal exceptions. A JavaScript host learns of an
            // end outside the program's own code from the call it made.
            includeTerminalExceptionReporter &&
                (!hasJavaScriptHost || includeFinalization || request.NativeCallbacks.Count != 0),
            includeFinalization,
            takesEdits || calledIntrinsics.Overlaps(WeakHandleIntrinsics),
            takesEdits || calledIntrinsics.Contains(RuntimeIntrinsic.RandomSeed),
            takesEdits || calledIntrinsics.Contains(RuntimeIntrinsic.ArraySetValue),
            // A process that reports no exceptions traps on an unhandled one after the hint.
            request.EntryPointProfile == WasmEntryPointProfile.Process && !includeTerminalExceptionReporter,
            takesEdits || calledIntrinsics.Contains(RuntimeIntrinsic.ObjectClone),
            takesEdits || calledIntrinsics.Contains(RuntimeIntrinsic.AllocateUninitializedArray),
            request.ReferenceWriteBarrier,
            calledIntrinsics.Contains(RuntimeIntrinsic.GcObjectGeneration),
            calledIntrinsics.Overlaps(EventLoopCollectionIntrinsics),
            calledIntrinsics.Contains(RuntimeIntrinsic.GcCollectYoung),
            request.SharedArrays is not null,
            calledIntrinsics.Contains(RuntimeIntrinsic.ReportDispatchMiss),
            request.SnapshotStartup,
            request.CheckAccesses,
            request.EmitStackTrace && takesEdits,
            takesEdits,
            takesEdits || calledIntrinsics.Contains(RuntimeIntrinsic.ReportUnobservedTaskException),
            hasJavaScriptHost,
            request.TestEntries && (request.RequestedExports.Count != 0 || !request.HostCallbacks.IsEmpty));
    }
}
