// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed record ModuleInitializerCall(int GuardAddress, int FunctionIndex);

internal sealed record RuntimeInitializationPlan
{
    public RuntimeInitializationPlan(
        int staticDataEnd,
        StackTraceMethodPlan stackTraceMethods,
        RuntimeImportSelection runtimeImportSelection = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(staticDataEnd);
        ArgumentNullException.ThrowIfNull(stackTraceMethods);
        StaticDataEnd = staticDataEnd;
        StackTraceMethods = stackTraceMethods;
        RuntimeImportSelection = runtimeImportSelection;
    }

    public int StaticDataEnd { get; }

    public StackTraceMethodPlan StackTraceMethods { get; }

    public RuntimeImportSelection RuntimeImportSelection { get; }

    // The room for types of a program that takes edits, and null for any other.
    public int? TypeCapacity { get; init; }

    // The function that registers the Type objects edits add; null in a program that takes none.
    public int? AddedTypeObjectsFunctionIndex { get; init; }

    public ImmutableArray<ModuleInitializerCall> ModuleInitializers { get; init; } = [];

    // What a call from the host checks before the method runs: that the static constructor of its class did.
    public IReadOnlyDictionary<string, StaticInitializerGuard> StaticInitializerGuards { get; init; } =
        ImmutableDictionary<string, StaticInitializerGuard>.Empty;

    public int? NativeCallbackReadinessAddress { get; init; }

    // The sidecar descriptor's address, which the initializer stores in the CoreLib word at
    // SidecarSlotAddress for CoreLib's sidecar readers.
    public int? SidecarDescriptorAddress { get; init; }
    public int? SidecarSlotAddress { get; init; }

    // The generated function every entry calls: it readies the runtime state, then runs the
    // module initializers, each once.
    public int? InitializerFunctionIndex { get; init; }

    // The generated function that readies the runtime state and runs no managed code. A
    // component's initialize export calls it during instantiation, which may not wait, while a
    // module initializer may wait as any entry's code may. Without module initializers it is
    // the function every entry calls. With a startup snapshot the build runs that function,
    // and this one resumes from what it left.
    public int? StateInitializerFunctionIndex { get; init; }

    // What an entry the host calls again and again asks before it calls the runtime; null for one that calls it each time,
    // as an entry that runs once does.
    public EntryTests? EntryTests { get; init; }

    // The generated function the build evaluates for a startup snapshot; null without one.
    public int? StartupSnapshotFunctionIndex { get; init; }
}
