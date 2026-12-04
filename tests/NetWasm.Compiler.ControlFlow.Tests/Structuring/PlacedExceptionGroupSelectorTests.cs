// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class PlacedExceptionGroupSelectorTests
{
    [Fact]
    public void ConstructorRequiresTheCollector() =>
        Assert.Equal("groups", Assert.Throws<ArgumentNullException>(() => new PlacedExceptionGroupSelector(null!)).ParamName);

    // With no group laid out inside an enclosing dispatcher or with its dispatcher built, the groups as built are the
    // method's, and the body is not walked.
    [Fact]
    public void WithoutEnclosedGroupsTheBuiltGroupsAreListed()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var collector = new FixedCollector([]);
        ImmutableArray<StructuredExceptionGroupDraft> built = [Group(0), Group(1)];

        var placed = Select(collector, state, built);

        Assert.Equal(built, placed);
        Assert.Equal(0, collector.Calls);
    }

    // Each group in the forms the body lays it out, in the built order; a group the body lays out in neither form stays
    // as built, so validation reports it.
    [Fact]
    public void EachGroupIsListedInTheFormsTheBodyReaches()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var plain = Group(0);
        var enclosedOnly = Group(1);
        var both = Group(2);
        var neither = Group(3);
        var enclosedOnlyCopy = enclosedOnly with { };
        var bothCopy = both with { };
        var neitherCopy = neither with { };
        state.EnclosedExceptionGroups.Add(enclosedOnly, enclosedOnlyCopy);
        state.EnclosedExceptionGroups.Add(both, bothCopy);
        state.EnclosedExceptionGroups.Add(neither, neitherCopy);
        var collector = new FixedCollector([plain, enclosedOnlyCopy, both, bothCopy]);

        var placed = Select(collector, state, [plain, enclosedOnly, both, neither]);

        Assert.Equal(1, collector.Calls);
        Assert.Collection(
            placed,
            group => Assert.Same(plain, group),
            group => Assert.Same(enclosedOnlyCopy, group),
            group => Assert.Same(both, group),
            group => Assert.Same(bothCopy, group),
            group => Assert.Same(neither, group));
    }

    // A group laid out on its own with its dispatcher built is listed in that form; without enclosed groups, the body is
    // not walked.
    [Fact]
    public void AGroupWhoseDispatcherWasBuiltIsListedWithIt()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var plain = Group(0);
        var pending = Group(1);
        var dispatched = pending with { };
        state.DispatchedExceptionGroups.Add(pending, dispatched);
        var collector = new FixedCollector([]);

        var placed = Select(collector, state, [plain, pending]);

        Assert.Equal(0, collector.Calls);
        Assert.Collection(
            placed,
            group => Assert.Same(plain, group),
            group => Assert.Same(dispatched, group));
    }

    // With enclosed groups too, the dispatched form stands in for the built one: listed when the body lays it out, or
    // when it lays out neither form.
    [Fact]
    public void TheDispatchedFormIsTheGroupsOwnBesideTheEnclosedOne()
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var both = Group(0);
        var neither = Group(1);
        var bothDispatched = both with { };
        var bothEnclosed = both with { };
        var neitherDispatched = neither with { };
        state.DispatchedExceptionGroups.Add(both, bothDispatched);
        state.DispatchedExceptionGroups.Add(neither, neitherDispatched);
        state.EnclosedExceptionGroups.Add(both, bothEnclosed);
        state.EnclosedExceptionGroups.Add(neither, neither with { });
        var collector = new FixedCollector([bothDispatched, bothEnclosed]);

        var placed = Select(collector, state, [both, neither]);

        Assert.Collection(
            placed,
            group => Assert.Same(bothDispatched, group),
            group => Assert.Same(bothEnclosed, group),
            group => Assert.Same(neitherDispatched, group));
    }

    private static ImmutableArray<StructuredExceptionGroupDraft> Select(
        IExceptionGroupCollector collector,
        ControlFlowStructuringState state,
        ImmutableArray<StructuredExceptionGroupDraft> built) =>
        ((IPlacedExceptionGroupSelector)new PlacedExceptionGroupSelector(collector)).Select(
            state,
            ControlFlowTestSupport.Validate(ControlFlowTestSupport.Body(
                CliValueKind.Void,
                0,
                [],
                ControlFlowTestSupport.I(0, CilOperation.Return))),
            built,
            StructuredSequenceDraft.Empty);

    private static StructuredExceptionGroupDraft Group(int offset) => new(offset, 1, [], [], []);

    // Answers the groups it was given, whatever the body.
    private sealed class FixedCollector(ImmutableArray<StructuredExceptionGroupDraft> groups) : IExceptionGroupCollector
    {
        public int Calls { get; private set; }

        public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method)
        {
            Calls++;
            return groups;
        }
    }
}
