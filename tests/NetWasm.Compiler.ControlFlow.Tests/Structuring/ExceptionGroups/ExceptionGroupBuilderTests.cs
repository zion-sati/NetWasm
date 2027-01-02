// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// How a group is put together from its children and its actors' answers.
public sealed class ExceptionGroupBuilderTests
{
    private readonly ControlFlowStructuringState _state = State();
    private readonly ExceptionGroupSource _parent = Group(Finally(1, 5));
    private readonly ExceptionGroupSource _first = Group(Finally(2, 1));
    private readonly ExceptionGroupSource _second = Group(Finally(4, 1));
    private readonly Actors _actors = new();

    [Fact]
    public void EveryActorIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("boundaries", () => new ExceptionGroupBuilder(null!, _actors, _actors, _actors, _actors, _actors, _actors));
        Assert.Throws<ArgumentNullException>("parts", () => new ExceptionGroupBuilder(_actors, null!, _actors, _actors, _actors, _actors, _actors));
        Assert.Throws<ArgumentNullException>("targets", () => new ExceptionGroupBuilder(_actors, _actors, null!, _actors, _actors, _actors, _actors));
        Assert.Throws<ArgumentNullException>("joins", () => new ExceptionGroupBuilder(_actors, _actors, _actors, null!, _actors, _actors, _actors));
        Assert.Throws<ArgumentNullException>("continuations", () => new ExceptionGroupBuilder(_actors, _actors, _actors, _actors, null!, _actors, _actors));
        Assert.Throws<ArgumentNullException>("dispatch", () => new ExceptionGroupBuilder(_actors, _actors, _actors, _actors, _actors, null!, _actors));
        Assert.Throws<ArgumentNullException>("clauses", () => new ExceptionGroupBuilder(_actors, _actors, _actors, _actors, _actors, _actors, null!));
    }

    [Fact]
    public void ChildrenAreBuiltLastFirstEachSeeingTheLaterOnes()
    {
        var draft = Build();

        Assert.Equal(["4 to 14 sees ", "2 to 12 sees 4", "1 to 8 sees "], _actors.Built);
        Assert.Equal([_first, _second], _actors.Children);
        Assert.Equal((1, 5), (draft.TryOffset, draft.TryLength));
        Assert.Same(_actors.Part, Assert.Single(draft.ProtectedParts));
        Assert.Same(_actors.Clause, Assert.Single(draft.Clauses));
        Assert.Empty(_state.ExceptionGroupsByEntry);
    }

    [Fact]
    public void WithNoDispatcherTheContinuationsKeepTheirCode()
    {
        var draft = Build();

        Assert.Same(_actors.Continuation, Assert.Single(draft.NormalContinuations));
        Assert.Null(draft.PendingContinuationDispatcher);
        Assert.Null(draft.ContinuationJoinBlock);
    }

    [Fact]
    public void TheGroupGoesOnWhereItsContinuationsMeet()
    {
        _actors.Joined = 9;

        Assert.Equal(9, Build().ContinuationJoinBlock);
        Assert.Equal(8, _actors.JoinBoundary);
    }

    [Fact]
    public void ADispatcherTakesTheContinuationsCode()
    {
        _actors.Dispatcher = new([7], 7, 9);

        var draft = Build();

        Assert.Same(_actors.Dispatcher, draft.PendingContinuationDispatcher);
        Assert.Equal(7, Assert.Single(draft.NormalContinuations).TargetOffset);
        Assert.Empty(draft.NormalContinuations[0].Body.Regions);
    }

    [Fact]
    public void AFailedChildLeavesNoGroupNamed()
    {
        _actors.Fails = 2;

        Assert.Throws<NotSupportedException>(Build);

        Assert.Empty(_state.ExceptionGroupsByEntry);
    }

    private StructuredExceptionGroupDraft Build()
    {
        var recursion = new HeapRecursion<StructuredExceptionGroupDraft>();
        var inputs = Inputs(Tree(_parent, (_first, Protected(_parent)), (_second, Protected(_parent))), _state);
        return recursion.Run(new ExceptionGroupBuilder(_actors, _actors, _actors, _actors, _actors, _actors, _actors)
            .Build(inputs, _parent, 8, recursion));
    }

    // Each actor's fixed answer; the children of the parent end ten past their trys.
    private sealed class Actors : IContinuationBoundaryFinder, IProtectedPartBuilder, IContinuationTargetPlanner, IContinuationJoiner, IContinuationBuilder,
        IContinuationDispatchPlanner, IExceptionClauseBuilder
    {
        private readonly ContinuationTarget[] _planned = [new(7, null, 10)];
        private readonly ContinuationTarget[] _targets = [new(7, null, 9)];

        public List<string> Built { get; } = [];

        public ExceptionGroupSource[] Children { get; private set; } = [];

        public StructuredExceptionPartDraft Part { get; } = new StructuredExceptionCodeDraft(Code(1));

        public StructuredExceptionClauseDraft Clause { get; } = new(Finally(1, 5), Code(2), null);

        public StructuredExceptionContinuationDraft Continuation { get; } = new(7, Code(7));

        public PendingContinuationDispatcher? Dispatcher { get; set; }

        public int Fails { get; set; }

        public int? Joined { get; set; }

        public int JoinBoundary { get; private set; }

        public JoinedContinuations Join(ExceptionGroupInputs inputs, ExceptionGroupSource group, ContinuationTarget[] targets, int continuationBoundary)
        {
            Assert.Same(_planned, targets);
            JoinBoundary = continuationBoundary;
            return new(_targets, group.TryOffset == 1 ? Joined : null);
        }

        public int[] Find(ExceptionGroupTree tree, ExceptionGroupSource[] children)
        {
            if (children.Length > 0) Children = children;
            return [.. children.Select(child => child.TryOffset + 10)];
        }

        public ImmutableArray<StructuredExceptionPartDraft> Build(ExceptionGroupInputs inputs, ExceptionGroupSource group,
            IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built)
        {
            if (group.TryOffset == Fails) throw new NotSupportedException();
            Assert.Equal(inputs.Tree.Children[group].Order(Comparer<ExceptionGroupSource>.Create((x, y) => x.TryOffset - y.TryOffset)),
                built.Keys.OrderBy(child => child.TryOffset));
            return [Part];
        }

        public ContinuationTarget[] Plan(ExceptionGroupInputs inputs, ExceptionGroupSource group, int continuationBoundary)
        {
            Built.Add($"{group.TryOffset} to {continuationBoundary} sees {string.Join(",", inputs.State.ExceptionGroupsByEntry.Keys)}");
            return _planned;
        }

        public ImmutableArray<StructuredExceptionContinuationDraft> Build(ControlFlowStructuringState state, ExceptionGroupSource group,
            ContinuationTarget[] targets)
        {
            Assert.Same(_targets, targets);
            return [Continuation];
        }

        public PendingContinuationDispatcher? Plan(ExceptionGroupInputs inputs, ExceptionGroupSource group, int continuationBoundary,
            ContinuationTarget[] targets, ImmutableArray<StructuredExceptionContinuationDraft> continuations)
        {
            Assert.Same(_targets, targets);
            return group.TryOffset == 1 ? Dispatcher : null;
        }

        ImmutableArray<StructuredExceptionClauseDraft> IExceptionClauseBuilder.Build(ExceptionGroupInputs inputs, ExceptionGroupSource group,
            IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built) => [Clause];
    }
}
