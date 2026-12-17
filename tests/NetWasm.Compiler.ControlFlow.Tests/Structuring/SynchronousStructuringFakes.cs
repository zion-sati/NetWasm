// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// Test doubles for the heap-recursive structuring capabilities, written as plain methods: each answers its call at
// once, when the heap stack reaches it.
internal abstract class SynchronousStructuredControlFlowBuilder : IStructuredControlFlowBuilder
{
    public abstract StructuredSequenceDraft Build(
        ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path);

    public abstract StructuredDispatcherDraft Build(
        ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        int? exitStop,
        HashSet<int> path);

    public IEnumerable<HeapCall<object?>> Structure(
        ControlFlowStructuringState state,
        int? start,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path)
    {
        yield return HeapCall.Return<object?>(Build(state, start, stop, allowed, path));
    }

    public IEnumerable<HeapCall<object?>> Structure(
        ControlFlowStructuringState state,
        int? entry,
        ImmutableHashSet<int> component,
        ImmutableHashSet<int> allowed,
        int? exitStop,
        HashSet<int> path)
    {
        yield return HeapCall.Return<object?>(Build(state, entry, component, allowed, exitStop, path));
    }
}

internal abstract class SynchronousSequenceStepExecutor : IStructuredSequenceStepExecutor
{
    public abstract StructuredSequenceStepResult Execute(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions);

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions)
    {
        yield return HeapCall.Return<object?>(Execute(
            structuredControlFlowBuilder,
            state,
            currentBlockOffset,
            stop,
            allowed,
            path,
            regions));
    }
}

internal abstract class SynchronousContinuationDispatcherBuilder : IContinuationDispatcherBuilder
{
    public abstract StructuredDispatcherDraft Build(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        IEnumerable<int> targets,
        int end);

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlow,
        ControlFlowStructuringState state,
        IEnumerable<int> targets,
        int end)
    {
        yield return HeapCall.Return<object?>(Build(structuredControlFlow, state, targets, end));
    }
}
