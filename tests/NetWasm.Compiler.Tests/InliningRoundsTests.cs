// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Devirtualization;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.NamedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class InliningRoundsTests
{
    [Fact]
    public void RevalidatesAndReappliesStaticDataOptimizationAfterInlining()
    {
        var events = new List<string>();
        var method = ValidationTestData.ManagedMethodBody();
        var first = method.Body with { MaxStack = 2 };
        var inlined = first with { MaxStack = 4 };
        var postInlining = first with { MaxStack = 5 };
        var final = first with { MaxStack = 3 };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(inlined);
        var validated = new ValidatedControlFlowGraph(
            graph,
            method.ControlFlow.EntryStacks,
            method.ControlFlow.InstructionEntryStacks);
        var optimizer = new RecordingOptimizer(events, first, postInlining);
        var inliner = new RecordingInliner(
            method.Method,
            first,
            inlined,
            events);
        var graphBuilder = new RecordingGraphBuilder(graph, events);
        var stackValidator = new RecordingStackValidator(
            graph,
            validated,
            events);
        var accessors = new RecordingCanonicalizer(
            postInlining,
            final,
            events);

        var result = new InliningRounds(optimizer, new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityDevirtualizer(), new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new KeptLocals())
            .Inline(method);

        Assert.Same(final, result);
        // Accessors are canonicalized before each round, a
        // body static data optimization changed is validated before it is
        // inlined, and the second round finds nothing more to inline.
        Assert.Equal(
            ["optimize", "accessors", "graph", "validate", "inline", "graph", "validate", "optimize", "accessors",
                "graph", "validate", "inline"],
            events);
        Assert.Collection(graphBuilder.Received,
            body => Assert.Same(first, body),
            body => Assert.Same(inlined, body),
            body => Assert.Same(final, body));
        Assert.Equal(2, optimizer.Received.Count);
        Assert.Same(method, optimizer.Received[0]);
        Assert.Same(method.Method, optimizer.Received[1].Method);
        Assert.Same(inlined, optimizer.Received[1].Body);
        Assert.Same(validated, optimizer.Received[1].ControlFlow);
        Assert.Same(first, inliner.ReceivedBody);
        Assert.Same(method.Method, inliner.ReceivedCaller);
        Assert.Same(validated.InstructionEntryStacks, inliner.ReceivedInstructionEntryStacks);
        Assert.Equal([first, postInlining], accessors.Received);
    }

    [Fact]
    public void ForwardsValidatedStackFactsOnlyForTheUnchangedBody()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var inliner = new RecordingInliner(method.Method, method.Body, method.Body);
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);
        var stackValidator = new RecordingStackValidator(
            method.ControlFlow.Graph,
            method.ControlFlow);

        var result = new InliningRounds(new RecordingOptimizer(method.Body), new NoFolding(), inliner, graphBuilder, stackValidator, new RecordingCanonicalizer(method.Body, method.Body), new IdentityDevirtualizer(), new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new KeptLocals())
            .Inline(method);

        Assert.Same(method.Body, result);
        Assert.Same(
            method.ControlFlow.InstructionEntryStacks,
            inliner.ReceivedInstructionEntryStacks);
        Assert.Empty(graphBuilder.Received);
        Assert.Equal(0, stackValidator.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentersStaticDataOptimizationBetweenBoundedInliningRounds(bool staticDataChanges)
    {
        var method = ValidationTestData.ManagedMethodBody();
        var optimizer = new GrowingOptimizer(staticDataChanges);
        var inliner = new GrowingInliner();
        var devirtualizer = new IdentityDevirtualizer();
        var stackValidator = new PassThroughStackValidator(method.ControlFlow);

        var result = new InliningRounds(optimizer, new NoFolding(), inliner, new ControlFlowGraphBuilderFactory().Create(), stackValidator, new IdentityCanonicalizer(), devirtualizer, new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new KeptLocals())
            .Inline(method);

        // Each round devirtualizes before inlining, and the last round's inlined
        // calls are devirtualized once more because no round is left to do it.
        Assert.Equal(InliningRounds.MaximumInliningDepth + 1, devirtualizer.Calls.Count);
        Assert.All(devirtualizer.Calls.SkipLast(1),
            stacks => Assert.Same(method.ControlFlow.InstructionEntryStacks, stacks));
        Assert.Empty(devirtualizer.Calls[^1]);

        Assert.Equal(InliningRounds.MaximumInliningDepth, inliner.Rounds.Count);
        Assert.Equal(InliningRounds.MaximumInliningDepth + 1, optimizer.Calls);
        // Every round's inliner sees the body's stack facts: carried over while static data optimization leaves the
        // inlined body alone, and validated again before the next round when it changes it.
        Assert.All(inliner.Rounds, stacks => Assert.Same(method.ControlFlow.InstructionEntryStacks, stacks));
        Assert.Equal(InliningRounds.MaximumInliningDepth +
            (staticDataChanges ? InliningRounds.MaximumInliningDepth - 1 : 0), stackValidator.Calls);
        Assert.Equal(method.Body.MaxStack + InliningRounds.MaximumInliningDepth * (staticDataChanges ? 2 : 1),
            result.MaxStack);
    }

    [Fact]
    public void FoldsConstantCallsBeforeEachInliningRound()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var folded = method.Body with { MaxStack = method.Body.MaxStack + 7 };
        var inliner = new RecordingInliner(method.Method, folded, folded);
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);

        var result = new InliningRounds(new RecordingOptimizer(method.Body), new FixedFolding(method.Body, folded), inliner, graphBuilder, new RecordingStackValidator(method.ControlFlow.Graph, method.ControlFlow), new RecordingCanonicalizer(folded, folded), new IdentityDevirtualizer(), new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new KeptLocals())
            .Inline(method);

        Assert.Same(folded, result);
        // Stack facts describe the body before folding, so the folded body is validated again for the inliner.
        Assert.Same(folded, Assert.Single(graphBuilder.Received));
        Assert.Same(method.ControlFlow.InstructionEntryStacks, inliner.ReceivedInstructionEntryStacks);
    }

    [Fact]
    public void ValidationFailureStopsPostInliningOptimizationAndCanonicalization()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var inlined = method.Body with { MaxStack = method.Body.MaxStack + 1 };
        var optimizer = new RecordingOptimizer(method.Body);
        var inliner = new RecordingInliner(method.Method, method.Body, inlined);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(inlined);
        var accessors = new RecordingCanonicalizer(method.Body, method.Body);

        Assert.Throws<InvalidOperationException>(() =>
            new InliningRounds(optimizer, new NoFolding(), inliner, new RecordingGraphBuilder(graph), new ThrowingStackValidator(), accessors, new IdentityDevirtualizer(), new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new KeptLocals())
                .Inline(method));

        Assert.Single(optimizer.Received);
        // Only the canonicalization before the first round ran.
        Assert.Equal([method.Body], accessors.Received);
    }

    // A reduction that rewrites the body before a round's inlining leaves stack facts that describe the body before
    // it, so the rewritten body is validated again for the devirtualizer and the inliner, which needs a call's stack
    // to inline a value-type method.
    [Fact]
    public void ValidatesABodyAReductionRewroteForTheInliner()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var reduced = method.Body with { MaxStack = method.Body.MaxStack + 3 };
        var facts = method.ControlFlow with { InstructionEntryStacks = Stacks([]) };
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);
        var devirtualizer = new IdentityDevirtualizer();
        var inliner = new CapturingInliner();

        var result = Rounds(new RecordingOptimizer(method.Body), inliner, graphBuilder,
            new QueuedStackValidator(facts), devirtualizer, new FixedFolding(method.Body, reduced)).Inline(method);

        Assert.Same(reduced, result);
        Assert.Same(reduced, Assert.Single(graphBuilder.Received));
        Assert.Same(facts.InstructionEntryStacks, Assert.Single(devirtualizer.Calls));
        var (body, stacks) = Assert.Single(inliner.Rounds);
        Assert.Same(reduced, body);
        Assert.Same(facts.InstructionEntryStacks, stacks);
    }

    // ldloca 0; newobj Box::.ctor; stobj Box; ret: the construction is stored to the local, which changes the stacks
    // the inliner reads, so the folded body is validated again.
    [Fact]
    public void ValidatesABodyTheConstructedStoreFoldRewroteForTheInliner()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var box = CliTypeIdentity.Named(ValidationTestData.Assembly, "", "Box", true);
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var constructor = new MethodInstanceModel(
            new MethodDefinitionModel(
                new(ValidationTestData.Assembly, 0x06000002),
                new(ValidationTestData.Assembly, 0x02000002),
                ".ctor",
                false,
                signature,
                1),
            box,
            [],
            signature);
        var body = method.Body with
        {
            Locals = [box.StackKind],
            Instructions =
            [
                new(0, 2, CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
                new(2, 7, CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
                new(7, 12, CilOperation.StoreObject, new CilOperand.TypeIdentity(box)),
                new(12, 13, CilOperation.Return, new CilOperand.None()),
            ],
            LocalSignatureTypes = [box],
        };
        var before = method.ControlFlow with
        {
            InstructionEntryStacks = Stacks(
                [], [CliValueKind.ManagedAddress], [CliValueKind.ManagedAddress, CliValueKind.ValueType], []),
        };
        var after = method.ControlFlow with { InstructionEntryStacks = Stacks([], [], [CliValueKind.ValueType], []) };
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);
        var devirtualizer = new IdentityDevirtualizer();
        var inliner = new CapturingInliner();

        var result = Rounds(new RecordingOptimizer(body), inliner, graphBuilder,
            new QueuedStackValidator(before, after), devirtualizer).Inline(method);

        var (folded, stacks) = Assert.Single(inliner.Rounds);
        Assert.Same(folded, result);
        Assert.Equal(
            [CilOperation.Nop, CilOperation.NewObject, CilOperation.StoreLocal, CilOperation.Return],
            folded.Instructions.Select(static instruction => instruction.Operation));
        Assert.Collection(graphBuilder.Received,
            validated => Assert.Same(body, validated),
            validated => Assert.Same(folded, validated));
        Assert.Same(before.InstructionEntryStacks, Assert.Single(devirtualizer.Calls));
        Assert.Same(after.InstructionEntryStacks, stacks);
    }

    // Inlining settles in its first round, whose constant folding saw the body.
    [Fact]
    public void ConstantsFoldOnceWhenInliningSettlesAtOnce()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var events = new List<string>();

        var result = Rounds(new RecordingOptimizer(method.Body), new CapturingInliner(),
            new RecordingGraphBuilder(method.ControlFlow.Graph),
            new RecordingStackValidator(method.ControlFlow.Graph, method.ControlFlow), new IdentityDevirtualizer(),
            constantCalls: new EventFolding(events, "constants")).Inline(method);

        Assert.Same(method.Body, result);
        Assert.Equal(["constants"], events);
    }

    // Every round inlines, so the last round's inlined calls fold their constants after their devirtualization.
    [Fact]
    public void TheLastRoundsInlinedCallsFoldTheirConstants()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var events = new List<string>();
        var devirtualizer = new IdentityDevirtualizer();

        Rounds(new GrowingOptimizer(false), new GrowingInliner(), new ControlFlowGraphBuilderFactory().Create(),
            new PassThroughStackValidator(method.ControlFlow), devirtualizer,
            constantCalls: new EventFolding(events, "constants")).Inline(method);

        Assert.Equal(Enumerable.Repeat("constants", InliningRounds.MaximumInliningDepth + 1), events);
        Assert.Equal(InliningRounds.MaximumInliningDepth + 1, devirtualizer.Calls.Count);
    }

    [Fact]
    public void AMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => Rounds(new RecordingOptimizer(), new CapturingInliner(),
            new ControlFlowGraphBuilderFactory().Create(), new ThrowingStackValidator(), new IdentityDevirtualizer()).Inline(null!));

    // Rounds whose other rewrites leave the body as it is.
    private static InliningRounds Rounds(
        IManagedMethodOptimizer staticDataViews,
        IManagedMethodInliner inliner,
        IControlFlowGraphBuilder graphBuilder,
        ITypedStackValidator stackValidator,
        IExactReceiverDevirtualizer devirtualizer,
        IPureCallReuser? pureCalls = null,
        IMethodSpecializer? constantCalls = null)
    {
        var identity = new IdentityLoops();
        return new(staticDataViews, constantCalls ?? new NoFolding(), inliner, graphBuilder, stackValidator, new IdentityCanonicalizer(),
            devirtualizer, identity, pureCalls ?? identity, identity, new ConstructedLocalStoreFolder(), new KeptLocals());
    }

    // The constructed-store body's instruction offsets.
    private static readonly int[] ConstructedStoreOffsets = [0, 2, 7, 12];

    // Entry stacks of the instructions at the constructed-store body's first offsets, in order.
    private static ImmutableDictionary<int, ImmutableArray<CliValueKind>> Stacks(
        params ImmutableArray<CliValueKind>[] stacks) =>
        ImmutableDictionary.CreateRange(stacks.Select(static (stack, index) =>
            KeyValuePair.Create(ConstructedStoreOffsets[index], stack)));

    private sealed class IdentityLoops : IReductionLoopRewriter, IPureCallReuser, ILoopInvariantCallHoister
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    private sealed class IdentityDevirtualizer : IExactReceiverDevirtualizer
    {
        public List<IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>> Calls { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> knownStacks)
        {
            Calls.Add(knownStacks);
            return body;
        }
    }

    private sealed class RecordingInliner(
        MethodInstanceModel expectedCaller,
        CilMethodBody expectedBody,
        CilMethodBody result,
        List<string>? events = null) : IManagedMethodInliner
    {
        public MethodInstanceModel? ReceivedCaller { get; private set; }
        public CilMethodBody? ReceivedBody { get; private set; }
        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>?
            ReceivedInstructionEntryStacks
        { get; private set; }

        public CilMethodBody Inline(
            MethodInstanceModel caller,
            CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            bool nested,
            bool smallOnly,
            IReadOnlySet<int>? planned = null)
        {
            Assert.Same(expectedCaller, caller);
            Assert.False(smallOnly);
            Assert.Equal(ReceivedBody is not null, nested);
            if (ReceivedBody is not null)
            {
                // A later round over the result has nothing more to inline.
                events?.Add("inline");
                return body;
            }
            Assert.Same(expectedBody, body);
            ReceivedCaller = caller;
            ReceivedBody = body;
            ReceivedInstructionEntryStacks = instructionEntryStacks;
            events?.Add("inline");
            return result;
        }
    }

    private sealed class RecordingOptimizer : IManagedMethodOptimizer
    {
        private readonly Queue<CilMethodBody> _results;
        private readonly List<string>? _events;

        public RecordingOptimizer(params CilMethodBody[] results)
            : this(null, results)
        {
        }

        public RecordingOptimizer(List<string>? events, params CilMethodBody[] results)
        {
            _events = events;
            _results = new(results);
        }

        public List<ManagedMethodBody> Received { get; } = [];

        public CilMethodBody Optimize(ManagedMethodBody method)
        {
            Received.Add(method);
            _events?.Add("optimize");
            return _results.Dequeue();
        }
    }

    // Canonicalizes the expected body to the result and leaves others as they are.
    private sealed class RecordingCanonicalizer(
        CilMethodBody expected,
        CilMethodBody result,
        List<string>? events = null) : ISimpleValueTypeAccessorCanonicalizer
    {
        public List<CilMethodBody> Received { get; } = [];

        public CilMethodBody Canonicalize(CilMethodBody body)
        {
            Received.Add(body);
            events?.Add("accessors");
            return ReferenceEquals(body, expected) ? result : body;
        }
    }

    // Gives every body the same graph and records the bodies in order.
    private sealed class RecordingGraphBuilder(
        ControlFlowGraph result,
        List<string>? events = null) : IControlFlowGraphBuilder
    {
        public List<CilMethodBody> Received { get; } = [];

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Received.Add(methodBody);
            events?.Add("graph");
            return result;
        }
    }

    private sealed class RecordingStackValidator(
        ControlFlowGraph expected,
        ValidatedControlFlowGraph result,
        List<string>? events = null) : ITypedStackValidator
    {
        public int Calls { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Assert.Same(expected, graph);
            Calls++;
            events?.Add("validate");
            return result;
        }
    }

    private sealed class NoFolding : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    // Records its name each time it runs.
    private sealed class EventFolding(List<string> events, string name) : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            events.Add(name);
            return body;
        }
    }

    private sealed class FixedFolding(CilMethodBody expected, CilMethodBody result) :
        IMethodSpecializer, IPureCallReuser
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, expected) ? result : body;
    }

    // The unused locals go before each round, so the inliner counts only the used ones, and the stacks need no second look.
    [Fact]
    public void EachRoundDropsTheUnusedLocalsBeforeItInlines()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var dropped = method.Body with { MaxStack = method.Body.MaxStack + 3 };
        var inliner = new RecordingInliner(method.Method, dropped, dropped);
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);

        var result = new InliningRounds(new RecordingOptimizer(method.Body), new NoFolding(), inliner, graphBuilder, new RecordingStackValidator(method.ControlFlow.Graph, method.ControlFlow), new RecordingCanonicalizer(dropped, dropped), new IdentityDevirtualizer(), new IdentityLoops(), new IdentityLoops(), new IdentityLoops(), new ConstructedLocalStoreFolder(), new FixedDropper(method.Body, dropped))
            .Inline(method);

        Assert.Same(dropped, result);
        Assert.Empty(graphBuilder.Received);
        Assert.Same(method.ControlFlow.InstructionEntryStacks, inliner.ReceivedInstructionEntryStacks);
    }

    private sealed class KeptLocals : IUnusedLocalDropper
    {
        public CilMethodBody Drop(CilMethodBody body) => body;
    }

    private sealed class FixedDropper(CilMethodBody expected, CilMethodBody dropped) : IUnusedLocalDropper
    {
        public CilMethodBody Drop(CilMethodBody body)
        {
            Assert.Same(expected, body);
            return dropped;
        }
    }

    private sealed class GrowingInliner : IManagedMethodInliner
    {
        public List<IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>> Rounds { get; } = [];

        public CilMethodBody Inline(
            MethodInstanceModel caller,
            CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            bool nested,
            bool smallOnly,
            IReadOnlySet<int>? planned = null)
        {
            // Only the first round sees calls from the original body, and the
            // rounds past the general depth take only small callees.
            Assert.Equal(Rounds.Count > 0, nested);
            Assert.Equal(Rounds.Count >= InliningRounds.GeneralInliningDepth, smallOnly);
            Rounds.Add(instructionEntryStacks);
            return body with { MaxStack = body.MaxStack + 1 };
        }
    }

    private sealed class GrowingOptimizer(bool changes) : IManagedMethodOptimizer
    {
        public int Calls { get; private set; }

        public CilMethodBody Optimize(ManagedMethodBody method)
        {
            // The first call sees the original body, which stays unchanged.
            return Calls++ > 0 && changes ? method.Body with { MaxStack = method.Body.MaxStack + 1 } : method.Body;
        }
    }

    private sealed class PassThroughStackValidator(ValidatedControlFlowGraph facts) : ITypedStackValidator
    {
        public int Calls { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Calls++;
            return new(graph, facts.EntryStacks, facts.InstructionEntryStacks);
        }
    }

    // Gives the stack facts in order, one per validation.
    private sealed class QueuedStackValidator(params ValidatedControlFlowGraph[] results) : ITypedStackValidator
    {
        private readonly Queue<ValidatedControlFlowGraph> _results = new(results);

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => _results.Dequeue();
    }

    // Records each round's body and stack facts and inlines nothing.
    private sealed class CapturingInliner : IManagedMethodInliner
    {
        public List<(CilMethodBody Body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> Stacks)> Rounds
        { get; } = [];

        public CilMethodBody Inline(
            MethodInstanceModel caller,
            CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            bool nested,
            bool smallOnly,
            IReadOnlySet<int>? planned = null)
        {
            Rounds.Add((body, instructionEntryStacks));
            return body;
        }
    }

    private sealed class IdentityCanonicalizer : ISimpleValueTypeAccessorCanonicalizer
    {
        public CilMethodBody Canonicalize(CilMethodBody body) => body;
    }

    private sealed class ThrowingStackValidator : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            throw new InvalidOperationException();
    }
}
