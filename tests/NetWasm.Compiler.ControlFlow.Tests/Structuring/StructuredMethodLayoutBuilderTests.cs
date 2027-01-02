// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class StructuredMethodLayoutBuilderTests
{
    [Fact]
    public void ConstructorRequiresEveryCapability()
    {
        IControlFlowStructuringStateBuilder states = new UnusedStateBuilder();
        IExceptionGroupStructurer exceptions = new UnusedExceptionGroupStructurer();
        IStructuredControlFlowBuilder flow = new UnusedStructuredControlFlowBuilder();
        IPlacedExceptionGroupSelector placed = new UnusedPlacedExceptionGroupSelector();

        Assert.Throws<ArgumentNullException>(() => new StructuredMethodLayoutBuilder(null!, exceptions, flow, placed));
        Assert.Throws<ArgumentNullException>(() => new StructuredMethodLayoutBuilder(states, null!, flow, placed));
        Assert.Throws<ArgumentNullException>(() => new StructuredMethodLayoutBuilder(states, exceptions, null!, placed));
        Assert.Throws<ArgumentNullException>(() => new StructuredMethodLayoutBuilder(states, exceptions, flow, null!));
        Assert.Throws<ArgumentNullException>(() => new StructuredMethodLayoutBuilder(states, exceptions, flow, placed).Build(null!));
    }

    private sealed class UnusedStateBuilder : IControlFlowStructuringStateBuilder
    {
        public ControlFlowStructuringState Build(ValidatedControlFlowGraph validated) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedPlacedExceptionGroupSelector : IPlacedExceptionGroupSelector
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Select(
            ControlFlowStructuringState state,
            ValidatedControlFlowGraph validated,
            ImmutableArray<StructuredExceptionGroupDraft> topLevel,
            StructuredSequenceDraft body) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedExceptionGroupStructurer : IExceptionGroupStructurer
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Structure(
            ControlFlowStructuringState state,
            ImmutableArray<CilExceptionRegion> regions) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedStructuredControlFlowBuilder : SynchronousStructuredControlFlowBuilder
    {
        public override StructuredSequenceDraft Build(
            ControlFlowStructuringState state,
            int? start,
            int? stop,
            ImmutableHashSet<int> allowed,
            HashSet<int> path) =>
            throw new InvalidOperationException();

        public override StructuredDispatcherDraft Build(
            ControlFlowStructuringState state,
            int? entry,
            ImmutableHashSet<int> component,
            ImmutableHashSet<int> allowed,
            int? exitStop,
            HashSet<int> path) =>
            throw new InvalidOperationException();
    }
}
