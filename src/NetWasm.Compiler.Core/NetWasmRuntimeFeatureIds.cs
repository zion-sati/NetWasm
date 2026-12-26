// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core;

public static class NetWasmRuntimeFeatureIds
{
    public const string ArraySetValue = "array-set-value";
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
    // An edit of the running program gives stack-trace symbols new names (a hot-reload build with stack traces).
    public const string StackTraceRenaming = "stack-trace-renaming";
    // The module ships with runtime setup evaluated (StartupSnapshotPolicy).
    public const string StartupSnapshot = "startup-snapshot";
    public const string StructuredCommandDiagnostics = "structured-command-diagnostics";
    // An edit of the running program registers new types (a hot-reload build).
    public const string TypeExtension = "type-extension";
    public const string UninitializedArrays = "uninitialized-arrays";
    public const string WeakHandles = "weak-handles";

    // Every feature a compiler may record, in ordinal order. The runtime pack's layout
    // reader and the hosting runtime-feature-ids.mjs mirror it; their tests fail on drift.
    public static ImmutableArray<string> All { get; } =
    [
        ArraySetValue,
        EphemeronHandles,
        Finalization,
        LocalTime,
        ObjectClone,
        ObjectGeneration,
        RandomSeed,
        ReferenceWriteBarrier,
        SharedArrays,
        StackTraceRenaming,
        StartupSnapshot,
        StructuredCommandDiagnostics,
        TypeExtension,
        UninitializedArrays,
        WeakHandles,
        YoungCollection,
    ];
}
