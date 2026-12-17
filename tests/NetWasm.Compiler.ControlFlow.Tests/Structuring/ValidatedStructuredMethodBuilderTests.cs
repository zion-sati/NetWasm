// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Final = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class ValidatedStructuredMethodBuilderTests
{
    [Fact]
    public void ConstructorRequiresEveryCapability()
    {
        IControlFlowStructuringStateBuilder states = new UnusedStateBuilder();
        IExceptionGroupStructurer exceptions = new UnusedExceptionGroupStructurer();
        IStructuredControlFlowBuilder flow = new UnusedStructuredControlFlowBuilder();
        IPlacedExceptionGroupSelector placed = new UnusedPlacedExceptionGroupSelector();
        IExceptionRegionOwnershipProjectorDraft exceptionRegionOwnership =
            new UnusedExceptionRegionOwnershipProjector();
        IStructuredControlFlowOwnershipResolverDraft ownership = new UnusedOwnershipResolver();
        IStructuredControlFlowValidatorDraft validator = new UnusedValidator();
        Final.IStructuredMethodCompleter completer = new UnusedCompleter();

        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                null!, exceptions, flow, placed, exceptionRegionOwnership, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, null!, flow, placed, exceptionRegionOwnership, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, null!, placed, exceptionRegionOwnership, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, flow, placed, null!, ownership, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, flow, placed, exceptionRegionOwnership, null!, validator, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, flow, placed, exceptionRegionOwnership, ownership, null!, completer));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, flow, placed, exceptionRegionOwnership, ownership, validator, null!));
        Assert.Throws<ArgumentNullException>(() =>
            new ValidatedStructuredMethodBuilder(
                states, exceptions, flow, null!, exceptionRegionOwnership, ownership, validator, completer));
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

    private sealed class UnusedExceptionRegionOwnershipProjector : IExceptionRegionOwnershipProjectorDraft
    {
        public StructuredMethodDraft Project(StructuredMethodDraft method) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedOwnershipResolver : IStructuredControlFlowOwnershipResolverDraft
    {
        public StructuredMethodDraft Resolve(StructuredMethodDraft method) => throw new InvalidOperationException();
    }

    private sealed class UnusedValidator : IStructuredControlFlowValidatorDraft
    {
        public void Validate(StructuredMethodDraft method) => throw new InvalidOperationException();
    }

    private sealed class UnusedCompleter : Final.IStructuredMethodCompleter
    {
        public Final.StructuredMethod Complete(StructuredMethodDraft draft) => throw new InvalidOperationException();
    }
}
