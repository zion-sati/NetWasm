// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Tests.Structuring;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests;

// Structured code nests as deep as its labeled blocks, conditionals and dispatchers: a switch through a table nests a
// labeled block per target, an else-if chain a conditional per arm. The browser compiler runs on the engine's stack,
// so no pass over a structured draft may cost a frame per level; each holds the nesting in a heap stack. An unreadable
// sequence at the bottom of the nesting throws there, so the exception's stack trace counts the frames between the
// pass and the bottom: the same at every depth, in every kind of container the pass walks into.
public sealed class StructuredNestingStackTests
{
    private const int Shallow = 10;
    private const int Deep = 110;

    private static readonly BasicBlock Condition = new(0, 0, []);

    private static readonly StructuredSequenceDraft Empty = new([]);

    // Every container but a sequence used as a region, which these passes leave as it is.
    public static TheoryData<DraftNesting> Containers =>
        [.. Enum.GetValues<DraftNesting>().Where(container => container != DraftNesting.Sequence)];

    // Every container a structural search walks into: a sequence used as a region, but not a dispatcher's exits.
    public static TheoryData<DraftNesting> SearchedContainers =>
        [.. Enum.GetValues<DraftNesting>().Where(container => container != DraftNesting.DispatcherExit)];

    [Theory]
    [MemberData(nameof(Containers))]
    public void ExceptionRegionOwnershipProjectionCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new ExceptionRegionOwnershipProjectorDraft(new NoGroups(), new NoParents())
            .Project(Method(body)));

    [Theory]
    [MemberData(nameof(Containers))]
    public void ControlFlowOwnershipProjectionCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new StructuredControlFlowOwnershipProjector()
            .Project(Method(body), ImmutableDictionary<int, int>.Empty.Add(Condition.Index, 0)));

    [Theory]
    [MemberData(nameof(Containers))]
    public void StructuredProjectionCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new StructuredControlFlowProjector().Project(
            body,
            Method(body),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty.Add(
                new(Condition.Index),
                new(new(Condition.Index), 0, [], [], new StructuredFallthroughExit(null)) { EndOffset = 1 }),
            ImmutableDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupId>.Empty,
            null));

    [Theory]
    [MemberData(nameof(SearchedContainers))]
    public void TheDispatcherSearchCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => StructuredDispatcherDrafts.Contains(body));

    [Theory]
    [MemberData(nameof(Containers))]
    public void OccurrenceCollectionCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new StructuredControlFlowOccurrenceCollector().Collect(body));

    [Theory]
    [MemberData(nameof(Containers))]
    public void DraftValidationCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new StructuredControlFlowValidatorDraft().Validate(Method(body)));

    [Theory]
    [MemberData(nameof(Containers))]
    public void ExceptionGroupCollectionCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new ExceptionGroupCollector().Collect(Method(body)));

    [Theory]
    [MemberData(nameof(SearchedContainers))]
    public void EndFinallyPlacementCostsNoFrameALevel(DraftNesting container) =>
        AssertNoFrameALevel(container, body => new EndFinallyPlacer().Place(body));

    // An exception group's code is walked on the same heap stack as the code around its region.
    [Fact]
    public void AnExceptionGroupsCodeCostsNoFrameALevel()
    {
        AssertNoFrameALevel(Grouped, body => new StructuredControlFlowOccurrenceCollector().Collect(body), Readable);
        AssertNoFrameALevel(Grouped, body => new StructuredControlFlowValidatorDraft().Validate(Method(body)), Readable);
        AssertNoFrameALevel(Grouped, body => new ExceptionGroupCollector().Collect(Method(body)), Readable);
        AssertNoFrameALevel(
            Grouped,
            body => new ExceptionRegionOwnershipProjectorDraft(new NestedGroups(), new EnclosingParents())
                .Project(Method(body)),
            Readable);
        AssertNoFrameALevel(
            Grouped,
            body => new StructuredControlFlowOwnershipProjector().Project(Method(body), ImmutableDictionary<int, int>.Empty),
            Readable);

        static StructuredSequenceDraft Readable(int depth) => Grouped(depth, readable: true);
    }

    // The structurer builds each nested sequence on the state's heap stack: the builder, its step chain and a step
    // that builds a sequence nested in its region (as a conditional, a loop or a switch does) cost no frame a level.
    [Fact]
    public void StructuringCostsNoFrameALevel() =>
        AssertNoFrameALevel(
            depth => depth,
            depth => Structure(new NestingStep(depth, readable: false)),
            depth => Structure(new NestingStep(depth, readable: true)));

    // So does a step that builds a dispatcher, each nested in an exit of the one before.
    [Fact]
    public void StructuringDispatchersCostsNoFrameALevel() =>
        AssertNoFrameALevel(
            depth => depth,
            depth => Structure(new NestingStep(depth, readable: false, dispatchers: true)),
            depth => Structure(new NestingStep(depth, readable: true, dispatchers: true)));

    private static void AssertNoFrameALevel(Func<int, int> depthOf, Action<int> unreadable, Action<int> readable) =>
        Assert.Equal(
            new StackTrace(StructuredNestingFixture.ThrownByTheBottom(
                () => unreadable(depthOf(Shallow)),
                () => readable(depthOf(Shallow)))).FrameCount,
            new StackTrace(StructuredNestingFixture.ThrownByTheBottom(
                () => unreadable(depthOf(Deep)),
                () => readable(depthOf(Deep)))).FrameCount);

    private static void Structure(NestingStep step)
    {
        var state = ControlFlowStructuringStateTestFactory.CreateSingleReturnBlock();
        var entry = state.Graph.Entry.Index;
        var builder = new StructuredControlFlowBuilder(new ExitToEntryShell(entry), new StructuredSequenceStepChain([step]));
        builder.Build(state, entry, null, state.Graph.ReachableBlocks, []);
    }

    // Nests a labeled block, or a dispatcher whose exit is the entry, around a sequence built from the entry again,
    // depth times; then throws, or, readable, ends the sequence.
    private sealed class NestingStep(int depth, bool readable, bool dispatchers = false) : IStructuredSequenceStepExecutor
    {
        private int _level;

        public IEnumerable<HeapCall<object?>> Structure(
            IStructuredControlFlowBuilder structuredControlFlowBuilder,
            ControlFlowStructuringState state,
            int currentBlockOffset,
            int? stop,
            ImmutableHashSet<int> allowed,
            HashSet<int> path,
            ImmutableArray<StructuredRegionDraft>.Builder regions)
        {
            if (_level++ < depth)
            {
                if (dispatchers)
                {
                    yield return HeapCall.Call(structuredControlFlowBuilder.Structure(
                        state, currentBlockOffset, [currentBlockOffset], allowed, null, []));
                    regions.Add(state.Returned<StructuredDispatcherDraft>());
                }
                else
                {
                    yield return HeapCall.Call(structuredControlFlowBuilder.Structure(
                        state, currentBlockOffset, stop, allowed, []));
                    regions.Add(new StructuredLabeledBlockDraft(currentBlockOffset, state.Returned<StructuredSequenceDraft>()));
                }
            }
            else if (!readable)
            {
                throw new InvalidOperationException("The bottom of the nesting.");
            }
            yield return HeapCall.Return<object?>(
                new StructuredSequenceStepResult(StructuredSequenceStepDisposition.Continue, null));
        }
    }

    // A dispatcher with one exit, to the entry.
    private sealed class ExitToEntryShell(int entry) : IExceptionAwareDispatcherShellBuilder
    {
        public ExceptionAwareDispatcherShell Build(
            ControlFlowStructuringState state,
            int? entryBlock,
            ImmutableHashSet<int> component,
            ImmutableHashSet<int> allowed,
            int? exitStop) =>
            new(new StructuredDispatcherDraft(null, [], [new(entry, StructuredSequenceDraft.Empty)]), []);
    }

    // The reducible structurer re-places a method (or a protected range) that structuring gave a dispatcher, a lowered
    // runtime-async body among them, by walking its dominator tree; that tree is as deep as the code's labels, if arms
    // and loops nest. The frames at the deepest block it places (read where it classifies a block's branch) are the
    // same at every depth.
    [Theory]
    [InlineData(ReducibleNesting.JoinLabel)]
    [InlineData(ReducibleNesting.IfArm)]
    [InlineData(ReducibleNesting.PreTestLoop)]
    [InlineData(ReducibleNesting.LabeledLoop)]
    public void PlacingReducibleCodeCostsNoFrameALevel(ReducibleNesting nesting) =>
        Assert.Equal(DeepestFrames(nesting, Shallow), DeepestFrames(nesting, Deep));

    public enum ReducibleNesting
    {
        // if (x > L) { ...; x ^= L; }: the code after each level is a join, a labeled block placed around the level.
        JoinLabel,
        // if (x > L) { ... } else return x;, never flattened as an else-if chain: each level is an if arm.
        IfArm,
        // while (x > L) { ...; x ^= L; }.
        PreTestLoop,
        // do { x++; ... } while (x < L);: a labeled loop.
        LabeledLoop,
    }

    private static int DeepestFrames(ReducibleNesting nesting, int depth)
    {
        var frames = new FrameRecordingBranches();
        Assert.NotNull(new ReducibleControlFlowStructurer(frames, frames, new IrreducibleCycleSplitter(), new OrderedComparisonArmFinder(), new OrderedChainNestingPolicy())
            .Structure(ControlFlowTestSupport.Validate(ReducibleNest(nesting, depth))));
        return frames.Deepest;
    }

    // Each level's code around the next; the innermost level's ends in a branch to the code that follows, a block the
    // structurer classifies.
    private static CilMethodBody ReducibleNest(ReducibleNesting nesting, int depth)
    {
        var code = new List<(CilOperation Operation, CilOperand? Operand, string? Target)>();
        var labels = new Dictionary<string, int>();
        void Add(CilOperation operation, CilOperand? operand = null) => code.Add((operation, operand, null));
        void Branch(CilOperation operation, string target) => code.Add((operation, null, target));
        void Mark(string label) => labels[label] = code.Count;
        void Argument(int value)
        {
            Add(CilOperation.LoadArgument, new CilOperand.Index(0));
            Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));
        }
        for (var level = 0; level < depth; level++)
        {
            switch (nesting)
            {
                case ReducibleNesting.JoinLabel:
                    Argument(level);
                    Branch(CilOperation.BranchIfLessThanOrEqualSigned, $"end{level}");
                    break;
                case ReducibleNesting.IfArm:
                    Argument(level);
                    Branch(CilOperation.BranchIfGreaterThanSigned, $"in{level}");
                    Add(CilOperation.LoadArgument, new CilOperand.Index(0));
                    Add(CilOperation.Return);
                    Mark($"in{level}");
                    break;
                case ReducibleNesting.PreTestLoop:
                    Mark($"head{level}");
                    Argument(level);
                    Branch(CilOperation.BranchIfLessThanOrEqualSigned, $"end{level}");
                    break;
                default:
                    Mark($"head{level}");
                    Argument(1);
                    Add(CilOperation.Add);
                    Add(CilOperation.StoreArgument, new CilOperand.Index(0));
                    break;
            }
        }
        Branch(CilOperation.Branch, "bottom");
        Mark("bottom");
        for (var level = depth - 1; level >= 0; level--)
        {
            switch (nesting)
            {
                case ReducibleNesting.JoinLabel or ReducibleNesting.PreTestLoop:
                    Argument(level);
                    Add(CilOperation.BitwiseXor);
                    Add(CilOperation.StoreArgument, new CilOperand.Index(0));
                    if (nesting == ReducibleNesting.PreTestLoop)
                        Branch(CilOperation.Branch, $"head{level}");
                    Mark($"end{level}");
                    break;
                case ReducibleNesting.LabeledLoop:
                    Argument(level);
                    Branch(CilOperation.BranchIfLessThanSigned, $"head{level}");
                    break;
            }
        }
        Add(CilOperation.LoadArgument, new CilOperand.Index(0));
        Add(CilOperation.Return);
        return ControlFlowTestSupport.Body(CliValueKind.I4, 2, [], [.. code.Select((instruction, offset) =>
            ControlFlowTestSupport.I(offset, instruction.Operation, instruction.Target is { } target
                ? new CilOperand.BranchTarget(labels[target])
                : instruction.Operand))]);
    }

    // Classifies branches as the compiler does and never flattens an else-if chain, recording the most frames below
    // either question.
    private sealed class FrameRecordingBranches : ICilConditionalBranchClassifier, IElseIfChainPolicy
    {
        public int Deepest { get; private set; }

        public bool Classify(CilOperation operation)
        {
            Record();
            return new CilConditionalBranchClassifier().Classify(operation);
        }

        public bool Flattens(int conditions)
        {
            Record();
            return false;
        }

        private void Record() => Deepest = Math.Max(Deepest, new StackTrace().FrameCount);
    }

    [Theory]
    [MemberData(nameof(StructuredContainers))]
    public void TargetValidationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => StructuredTargetValidatorFactory.Create().Validate(method));

    [Theory]
    [MemberData(nameof(StructuredContainers))]
    public void EdgeValidationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => new StructuredEdgeValidator().Validate(method));

    [Theory]
    [MemberData(nameof(StructuredContainers))]
    public void ExceptionValidationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => new StructuredExceptionValidatorFactory().Create().Validate(method));

    [Theory]
    [MemberData(nameof(StructuredContainers))]
    public void BlockOwnershipValidationCostsNoFrameALevel(StructuredNesting container) =>
        AssertNoFrameALevel(container, method => new StructuredBlockOwnershipValidator().Validate(method));

    public static TheoryData<StructuredNesting> StructuredContainers => [.. Enum.GetValues<StructuredNesting>()];

    private static void AssertNoFrameALevel(StructuredNesting container, Action<StructuredMethod> walk) =>
        Assert.Equal(
            new StackTrace(StructuredNestingFixture.ThrowsAtTheBottom(container, Shallow, walk)).FrameCount,
            new StackTrace(StructuredNestingFixture.ThrowsAtTheBottom(container, Deep, walk)).FrameCount);

    private static void AssertNoFrameALevel(DraftNesting container, Action<StructuredSequenceDraft> walk) =>
        AssertNoFrameALevel(depth => Nest(container, depth), walk, depth => Nest(container, depth, readable: true));

    // The frames a walk adds per level, from where it throws at the bottom of a shallow and of a deep nesting. A
    // tiered-up method may inline a frame, so the deep count is compared with the shallow one, never with a constant.
    private static void AssertNoFrameALevel(
        Func<int, StructuredSequenceDraft> nest,
        Action<StructuredSequenceDraft> walk,
        Func<int, StructuredSequenceDraft> readable) =>
        Assert.Equal(FramesAtTheBottom(Shallow, nest, walk, readable), FramesAtTheBottom(Deep, nest, walk, readable));

    private static int FramesAtTheBottom(
        int depth,
        Func<int, StructuredSequenceDraft> nest,
        Action<StructuredSequenceDraft> walk,
        Func<int, StructuredSequenceDraft> readable) =>
        new StackTrace(StructuredNestingFixture.ThrownByTheBottom(
            () => walk(nest(depth)),
            () => walk(readable(depth)))).FrameCount;

    // A sequence of default regions cannot be read: a walk throws when it reaches it.
    private static StructuredSequenceDraft Nest(DraftNesting container, int depth, bool readable = false)
    {
        var body = readable ? Empty : new StructuredSequenceDraft(default);
        for (var level = 0; level < depth; level++)
        {
            body = new StructuredSequenceDraft([Wrap(container, level, body)]);
        }

        return body;
    }

    // Exception groups nested in one another's protected code, the deepest one's code unreadable.
    private static StructuredSequenceDraft Grouped(int depth) => Grouped(depth, readable: false);

    private static StructuredSequenceDraft Grouped(int depth, bool readable)
    {
        var body = readable ? Empty : new StructuredSequenceDraft(default);
        for (var level = 0; level < depth; level++)
        {
            var group = new StructuredExceptionGroupDraft(level, 1, [new StructuredExceptionCodeDraft(body)], [], []);
            body = new StructuredSequenceDraft([new StructuredExceptionRegionDraft(group, null)]);
        }

        return body;
    }

    private static StructuredRegionDraft Wrap(DraftNesting container, int level, StructuredSequenceDraft body) =>
        container switch
        {
            DraftNesting.LabeledBlock => new StructuredLabeledBlockDraft(level, body),
            DraftNesting.LabeledLoop => new StructuredLabeledLoopDraft(level, body),
            DraftNesting.WhenTrue => new StructuredIfDraft(Condition, body, Empty),
            DraftNesting.WhenFalse => new StructuredIfDraft(Condition, Empty, body),
            DraftNesting.LoopBody => new StructuredLoopDraft(Condition, true, body, Empty, Empty),
            DraftNesting.LoopContinueBody => new StructuredLoopDraft(Condition, true, Empty, body, Empty),
            DraftNesting.LoopExitBody => new StructuredLoopDraft(Condition, true, Empty, Empty, body),
            DraftNesting.PostTestLoopBody => new StructuredPostTestLoopDraft(body, Condition, true, Empty, Empty),
            DraftNesting.PostTestLoopContinueBody => new StructuredPostTestLoopDraft(Empty, Condition, true, body, Empty),
            DraftNesting.PostTestLoopExitBody => new StructuredPostTestLoopDraft(Empty, Condition, true, Empty, body),
            DraftNesting.DispatcherExit => new StructuredDispatcherDraft(null, [], [new(level, body)]),
            DraftNesting.Sequence => body,
            _ => throw new ArgumentOutOfRangeException(nameof(container)),
        };

    private static StructuredMethodDraft Method(StructuredSequenceDraft body) =>
        new(default!, body, [], []);

    public enum DraftNesting
    {
        LabeledBlock,
        LabeledLoop,
        WhenTrue,
        WhenFalse,
        LoopBody,
        LoopContinueBody,
        LoopExitBody,
        PostTestLoopBody,
        PostTestLoopContinueBody,
        PostTestLoopExitBody,
        DispatcherExit,
        Sequence,
    }

    // The groups of a Grouped nesting, outermost first.
    private sealed class NestedGroups : IExceptionGroupCollector
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method)
        {
            var groups = ImmutableArray.CreateBuilder<StructuredExceptionGroupDraft>();
            var body = method.Body;
            while (!body.Regions.IsDefaultOrEmpty && body.Regions[0] is StructuredExceptionRegionDraft region)
            {
                groups.Add(region.Group);
                body = ((StructuredExceptionCodeDraft)region.Group.ProtectedParts[0]).Body;
            }
            return groups.ToImmutable();
        }
    }

    // Each group of a Grouped nesting is the parent of the one in its code.
    private sealed class EnclosingParents : IExceptionGroupParentMapBuilder
    {
        public IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> Build(
            ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups)
        {
            var parents = new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>(
                ReferenceEqualityComparer.Instance);
            StructuredExceptionGroupDraft? parent = null;
            foreach (var group in exceptionGroups)
            {
                parents.Add(group, parent);
                parent = group;
            }
            return parents;
        }
    }

    private sealed class NoGroups : IExceptionGroupCollector
    {
        public ImmutableArray<StructuredExceptionGroupDraft> Collect(StructuredMethodDraft method) => [];
    }

    private sealed class NoParents : IExceptionGroupParentMapBuilder
    {
        public IReadOnlyDictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?> Build(
            ImmutableArray<StructuredExceptionGroupDraft> exceptionGroups) =>
            new Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft?>();
    }
}
