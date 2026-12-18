// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Builds structured code on the state's heap stack (ControlFlowStructuringState.Calls): each method is heap-recursive,
// yielding the builds nested in it as calls, and returns its draft.
internal interface IStructuredControlFlowBuilder
{
    // Returns the StructuredSequenceDraft from start up to stop.
    IEnumerable<HeapCall<object?>> Structure(
        ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path);

    // Returns the StructuredDispatcherDraft over the component, entered at entry.
    IEnumerable<HeapCall<object?>> Structure(
        ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        int? exitStop,
        HashSet<int> path);
}

// The builds a structuring starts from outside the builder: each runs to completion on the state's heap stack.
internal static class StructuredControlFlowBuilderExtensions
{
    public static StructuredSequenceDraft Build(
        this IStructuredControlFlowBuilder builder,
        ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(state);
        return (StructuredSequenceDraft)state.Calls.Run(builder.Structure(state, start, stop, allowed, path))!;
    }

    public static StructuredDispatcherDraft Build(
        this IStructuredControlFlowBuilder builder,
        ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        int? exitStop,
        HashSet<int> path)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(state);
        return (StructuredDispatcherDraft)state.Calls.Run(
            builder.Structure(state, entry, component, allowed, exitStop, path))!;
    }
}
