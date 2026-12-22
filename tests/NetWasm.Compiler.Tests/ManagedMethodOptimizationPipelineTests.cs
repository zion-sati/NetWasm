// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Devirtualization;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ManagedMethodOptimizationPipelineTests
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

        var result = new ManagedMethodOptimizationPipeline(
            optimizer,
            new NoFolding(),
            new NoFolding(),
            inliner,
            graphBuilder,
            stackValidator,
            accessors,
            new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
            .Optimize(method);

        Assert.Same(final, result);
        // Accessors are canonicalized before each round and after the last, a
        // body static data optimization changed is validated before it is
        // inlined, and the second round finds nothing more to inline.
        Assert.Equal(
            ["optimize", "accessors", "graph", "validate", "inline", "graph", "validate", "optimize", "accessors",
                "graph", "validate", "inline", "accessors"],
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
        Assert.Equal([first, postInlining, final], accessors.Received);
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

        var result = new ManagedMethodOptimizationPipeline(
            new RecordingOptimizer(method.Body),
            new NoFolding(),
            new NoFolding(),
            inliner,
            graphBuilder,
            stackValidator,
            new RecordingCanonicalizer(method.Body, method.Body),
            new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
            .Optimize(method);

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

        var result = new ManagedMethodOptimizationPipeline(
            optimizer,
            new NoFolding(),
            new NoFolding(),
            inliner,
            new ControlFlowGraphBuilderFactory().Create(),
            stackValidator,
            new IdentityCanonicalizer(),
            new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), devirtualizer, new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
            .Optimize(method);

        // Each round devirtualizes before inlining, and the last round's inlined
        // calls are devirtualized once more because no round is left to do it.
        Assert.Equal(ManagedMethodOptimizationPipeline.MaximumInliningDepth + 1, devirtualizer.Calls.Count);
        Assert.All(devirtualizer.Calls.SkipLast(1),
            stacks => Assert.Same(method.ControlFlow.InstructionEntryStacks, stacks));
        Assert.Empty(devirtualizer.Calls[^1]);

        Assert.Equal(ManagedMethodOptimizationPipeline.MaximumInliningDepth, inliner.Rounds.Count);
        Assert.Equal(ManagedMethodOptimizationPipeline.MaximumInliningDepth + 1, optimizer.Calls);
        // Every round's inliner sees the body's stack facts: carried over while static data optimization leaves the
        // inlined body alone, and validated again before the next round when it changes it.
        Assert.All(inliner.Rounds, stacks => Assert.Same(method.ControlFlow.InstructionEntryStacks, stacks));
        Assert.Equal(ManagedMethodOptimizationPipeline.MaximumInliningDepth +
            (staticDataChanges ? ManagedMethodOptimizationPipeline.MaximumInliningDepth - 1 : 0), stackValidator.Calls);
        Assert.Equal(method.Body.MaxStack + ManagedMethodOptimizationPipeline.MaximumInliningDepth * (staticDataChanges ? 2 : 1),
            result.MaxStack);
    }

    [Fact]
    public void FoldsConstantCallsBeforeEachInliningRound()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var folded = method.Body with { MaxStack = method.Body.MaxStack + 7 };
        var inliner = new RecordingInliner(method.Method, folded, folded);
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);

        var result = new ManagedMethodOptimizationPipeline(
            new RecordingOptimizer(method.Body),
            new FixedFolding(method.Body, folded),
            new NoFolding(),
            inliner,
            graphBuilder,
            new RecordingStackValidator(method.ControlFlow.Graph, method.ControlFlow),
            new RecordingCanonicalizer(folded, folded),
            new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
            .Optimize(method);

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
            new ManagedMethodOptimizationPipeline(
                optimizer,
                new NoFolding(),
                new NoFolding(),
                inliner,
                new RecordingGraphBuilder(graph),
                new ThrowingStackValidator(),
                accessors,
                new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
                .Optimize(method));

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

        var result = Pipeline(new RecordingOptimizer(method.Body), inliner, graphBuilder,
            new QueuedStackValidator(facts), devirtualizer, new FixedFolding(method.Body, reduced)).Optimize(method);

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

        var result = Pipeline(new RecordingOptimizer(body), inliner, graphBuilder,
            new QueuedStackValidator(before, after), devirtualizer).Optimize(method);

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

    // Inlining settles in its first round, whose constant folding saw every inlined body, so the constant queries left
    // answer next, and the passes after inlining see their answer.
    [Fact]
    public void ConstantQueriesLeftAnswerOnceInliningSettles()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var answered = method.Body with { MaxStack = method.Body.MaxStack + 5 };
        var events = new List<string>();

        var result = Pipeline(new RecordingOptimizer(method.Body), new CapturingInliner(),
            new RecordingGraphBuilder(method.ControlFlow.Graph),
            new RecordingStackValidator(method.ControlFlow.Graph, method.ControlFlow), new IdentityDevirtualizer(),
            constantCalls: new EventFolding(events, "constants", method.Body, method.Body),
            unknownConstants: new EventFolding(events, "unknown", method.Body, answered)).Optimize(method);

        Assert.Same(answered, result);
        Assert.Equal(["constants", "unknown"], events);
    }

    // Every round inlines, so the last round's inlined calls fold their constants after their devirtualization, and
    // only then do the queries left answer.
    [Fact]
    public void TheLastRoundsInlinedCallsFoldTheirConstantsBeforeTheQueriesLeftAnswer()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var events = new List<string>();
        var devirtualizer = new IdentityDevirtualizer();

        Pipeline(new GrowingOptimizer(false), new GrowingInliner(), new ControlFlowGraphBuilderFactory().Create(),
            new PassThroughStackValidator(method.ControlFlow), devirtualizer,
            constantCalls: new EventFolding(events, "constants", null, null),
            unknownConstants: new EventFolding(events, "unknown", null, null)).Optimize(method);

        Assert.Equal(
            [.. Enumerable.Repeat("constants", ManagedMethodOptimizationPipeline.MaximumInliningDepth + 1), "unknown"],
            events);
        Assert.Equal(ManagedMethodOptimizationPipeline.MaximumInliningDepth + 1, devirtualizer.Calls.Count);
    }

    [Fact]
    public void RejectsMissingCapabilitiesAndMethod()
    {
        var method = ValidationTestData.ManagedMethodBody();
        var optimizer = new RecordingOptimizer(method.Body);
        var inliner = new RecordingInliner(method.Method, method.Body, method.Body);
        var graphBuilder = new RecordingGraphBuilder(method.ControlFlow.Graph);
        var stackValidator = new RecordingStackValidator(
            method.ControlFlow.Graph,
            method.ControlFlow);
        var accessors = new RecordingCanonicalizer(method.Body, method.Body);

        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                null!, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, null!, new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), null!, inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), null!, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, null!, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, null!, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder())
                .Optimize(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new IdentityArrayBounds(), new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!, new ConstructedLocalStoreFolder()));
        Assert.Throws<ArgumentNullException>(() =>
            new ManagedMethodOptimizationPipeline(
                optimizer, new NoFolding(), new NoFolding(), inliner, graphBuilder, stackValidator, accessors, new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityDevirtualizer(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new NoFolding(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), new IdentityArrayBounds(), null!));
    }

    // A pipeline whose other passes leave the body as it is.
    private static ManagedMethodOptimizationPipeline Pipeline(
        IManagedMethodOptimizer staticDataViews,
        IManagedMethodInliner inliner,
        IControlFlowGraphBuilder graphBuilder,
        ITypedStackValidator stackValidator,
        IExactReceiverDevirtualizer devirtualizer,
        IPureCallReuser? pureCalls = null,
        IMethodSpecializer? constantCalls = null,
        IMethodSpecializer? unknownConstants = null)
    {
        var identity = new IdentityArrayBounds();
        return new(
            staticDataViews, constantCalls ?? new NoFolding(), unknownConstants ?? new NoFolding(), inliner, graphBuilder, stackValidator, new IdentityCanonicalizer(),
            identity, identity, identity, identity, devirtualizer, new NoFolding(), identity, identity, identity, identity,
            identity, pureCalls ?? identity, identity, identity, identity, identity, identity, identity, identity,
            identity, identity, identity, identity, identity, identity, identity, identity, identity, identity,
            identity, identity, identity, identity, identity, identity, new NoFolding(), identity, identity, identity,
            identity, identity, identity, new ConstructedLocalStoreFolder());
    }

    // The constructed-store body's instruction offsets.
    private static readonly int[] ConstructedStoreOffsets = [0, 2, 7, 12];

    // Entry stacks of the instructions at the constructed-store body's first offsets, in order.
    private static ImmutableDictionary<int, ImmutableArray<CliValueKind>> Stacks(
        params ImmutableArray<CliValueKind>[] stacks) =>
        ImmutableDictionary.CreateRange(stacks.Select(static (stack, index) =>
            KeyValuePair.Create(ConstructedStoreOffsets[index], stack)));

    private sealed class IdentityArrayBounds : IArrayBoundsCheckEliminator, IArrayLoopUnroller, IArrayAddressInductionRewriter, IRepeatedArrayAccessEliminator,
        IRvaSpanLocalEliminator, ILocalAddressDereferenceFolder, IIdempotentLoopCollapser, IArrayLoopIdiomRewriter,
        IReductionLoopRewriter, IPureCallReuser, ILoopInvariantCallHoister, IElementwiseLoopVectorizer, ILoopStoreForwarder, IConditionalStoreMerger, IFieldLoadReuser, IQuotientReuser, IIntegerCheckEliminator,
        IBeforeFieldInitEntryInitializer, IInitializedStaticAccessProver, IDeadLoopEliminator, IEmptyFinallyRemover, IFinallyCloner, IWalkLoopUnroller, IConstantTripLoopUnroller, ILoopInvariantExpressionHoister, IByRefLoopVersioner, IAddressInductionRewriter, IWholeLocalBlockCopyFolder, IRangeBranchRewriter,
        IStructLocalScalarReplacer, ILoopArgumentLocalizer, IBlockLocalSlotSharer, NetWasm.Compiler.Analysis.NullChecks.IByRefNullCheckEliminator, NetWasm.Compiler.Analysis.Allocations.INonEscapingAllocationReplacer,
        NetWasm.Compiler.Analysis.NullChecks.IObjectNullCheckEliminator, INextIndexLoopNormalizer, ILoopInvariantSlotVersioner,
        ISelfTailCallLooper, NetWasm.Compiler.Analysis.DeadValues.IDeadValueEliminator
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
            bool smallOnly)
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

    // Records its name each time it runs, and returns result for expected (null: returns what it is given).
    private sealed class EventFolding(List<string> events, string name, CilMethodBody? expected, CilMethodBody? result) :
        IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            events.Add(name);
            return expected is not null && ReferenceEquals(body, expected) ? result! : body;
        }
    }

    private sealed class FixedFolding(CilMethodBody expected, CilMethodBody result) :
        IMethodSpecializer, IPureCallReuser
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, expected) ? result : body;
    }

    private sealed class GrowingInliner : IManagedMethodInliner
    {
        public List<IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>> Rounds { get; } = [];

        public CilMethodBody Inline(
            MethodInstanceModel caller,
            CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
            bool nested,
            bool smallOnly)
        {
            // Only the first round sees calls from the original body, and the
            // rounds past the general depth take only small callees.
            Assert.Equal(Rounds.Count > 0, nested);
            Assert.Equal(Rounds.Count >= ManagedMethodOptimizationPipeline.GeneralInliningDepth, smallOnly);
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
            bool smallOnly)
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
