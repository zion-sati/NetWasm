// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core;

public static class NetWasmRuntimeFeatureIds
{
    public const string ArraySetValue = "array-set-value";
    // The program can reach a dispatch miss, which the runtime reports before the program traps.
    public const string DispatchMissReport = "dispatch-miss-report";
    public const string EphemeronHandles = "ephemeron-handles";
    public const string Finalization = "finalization";
    public const string LocalTime = "local-time";
    public const string ObjectClone = "object-clone";
    public const string ObjectGeneration = "object-generation";
    public const string YoungCollection = "young-collection";
    public const string RandomSeed = "random-seed";
    public const string ReferenceWriteBarrier = "reference-write-barrier";
    // The program allocates shared arrays (SharedArrayShapes): their casts, copies and stores.
    public const string SharedArrays = "shared-arrays";
    // The program records managed stack traces (NetWasmManagedStackTrace).
    public const string StackTrace = "stack-trace";
    // An edit of the running program gives stack-trace symbols new names (a hot-reload build with stack traces).
    public const string StackTraceRenaming = "stack-trace-renaming";
    // The module ships with runtime setup evaluated (StartupSnapshotPolicy).
    public const string StartupSnapshot = "startup-snapshot";
    // The program calls the functions that make and read strong handles, by which a host or an unfinished operation holds
    // an object.
    public const string StrongHandles = "strong-handles";
    public const string StructuredCommandDiagnostics = "structured-command-diagnostics";
    // An edit of the running program registers new types (a hot-reload build).
    public const string TypeExtension = "type-extension";
    // The program's process traps on an unhandled exception after the runtime's hint.
    public const string UnhandledExceptionReport = "unhandled-exception-report";
    public const string UninitializedArrays = "uninitialized-arrays";
    // The program can finalize a failed task whose exception nothing read.
    public const string UnobservedTaskReport = "unobserved-task-report";
    // The program calls the functions that enter, leave and unwind value frames, which hold the locals whose address is
    // taken.
    public const string ValueFrames = "value-frames";
    public const string WeakHandles = "weak-handles";

    // Every feature a compiler may record, in ordinal order. The runtime pack's layout
    // reader and the hosting runtime-feature-ids.mjs mirror it; their tests fail on drift.
    public static ImmutableArray<string> All { get; } =
    [
        ArraySetValue,
        DispatchMissReport,
        EphemeronHandles,
        Finalization,
        LocalTime,
        ObjectClone,
        ObjectGeneration,
        RandomSeed,
        ReferenceWriteBarrier,
        SharedArrays,
        StackTrace,
        StackTraceRenaming,
        StartupSnapshot,
        StrongHandles,
        StructuredCommandDiagnostics,
        TypeExtension,
        UnhandledExceptionReport,
        UninitializedArrays,
        UnobservedTaskReport,
        ValueFrames,
        WeakHandles,
        YoungCollection,
    ];
}
