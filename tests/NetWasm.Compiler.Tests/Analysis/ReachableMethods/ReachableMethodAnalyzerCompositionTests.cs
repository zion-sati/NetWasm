// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// The composition wires the actors of the analysis to the collaborators it is given.
public sealed class ReachableMethodAnalyzerCompositionTests
{
    [Fact]
    public void TheAnalyzerReadsOptimizesAndAnalyzesTheMethodsBodyWithTheCollaboratorsItIsGiven()
    {
        var body = Straight(2);
        var optimizer = new Optimizer();
        var instructions = new Instructions();
        var analyzer = Create(body, optimizer, instructions);

        var analysis = analyzer.Analyze(new(Method));

        Assert.Equal(body.Instructions, optimizer.Received!.Body.Instructions);
        Assert.Same(Method, optimizer.Received.Body.MethodInstance);
        Assert.Same(optimizer.Result, analysis.Body.Body);
        Assert.Same(optimizer.Result, instructions.Request!.Body);
        Assert.Same(Method, analysis.Method);
        Assert.False(analysis.OptimizedAgain);
        Assert.Empty(analysis.TypeSwitchGroups);
    }

    [Fact]
    public void ACollaboratorThatIsMissingFailsWhenTheAnalyzerIsMade()
    {
        Assert.Throws<ArgumentNullException>(() => ReachableMethodAnalyzerComposition.Create(
            null!, new UnusedTypeRepository(), new UnusedFieldRepository(), new UnusedMethodRepository(), new Specializer(), new Optimizer(),
            new Proofs(), new ArrayStores(), new Discovery(), new Validators(), new Graphs(), new Instructions(), new Partitioner(),
            MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), new UnusedTypeRepository(), new UnusedFieldRepository()), new NoMethodItems()));
    }

    private static IReachableMethodAnalyzer Create(CilMethodBody body, Optimizer optimizer, Instructions instructions) =>
        ReachableMethodAnalyzerComposition.Create(
            new Reader(body), new UnusedTypeRepository(), new UnusedFieldRepository(), new UnusedMethodRepository(), new Specializer(),
            optimizer, new Proofs(), new ArrayStores(), new Discovery(), new Validators(), new Graphs(), instructions, new Partitioner(),
            MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), new UnusedTypeRepository(), new UnusedFieldRepository()), new NoMethodItems());

    private sealed class Reader(CilMethodBody body) : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => body;

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => body;
    }

    private sealed class Specializer : IMethodSpecializer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }

    private sealed class Optimizer : IManagedMethodOptimizer
    {
        public ManagedMethodBody? Received { get; private set; }

        public CilMethodBody? Result { get; private set; }

        public CilMethodBody Optimize(ManagedMethodBody method)
        {
            Received = method;
            return Result = method.Body with { MaxStack = method.Body.MaxStack + 1 };
        }
    }

    private sealed class Proofs : IMethodBodyProver
    {
        public CilMethodBody Prove(CilMethodBody body) => body;
    }

    private sealed class ArrayStores : IArrayStoreProver
    {
        public CilMethodBody Prove(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks) => body;
    }

    private sealed class Discovery : IImplicitExceptionDiscovery
    {
        public ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction) => [];
    }

    private sealed class Validators : ITypedStackValidatorFactory, ITypedStackValidator
    {
        public ITypedStackValidator Create(ITypeRepository types, IFieldRepository fields, IMethodRepository methods) => this;

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(
            graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            graph.Blocks.SelectMany(block => block.Instructions).ToImmutableDictionary(instruction => instruction.Offset, _ => ImmutableArray<CliValueKind>.Empty));
    }

    private sealed class Graphs : IControlFlowGraphBuilder
    {
        public ControlFlowGraph Build(CilMethodBody methodBody) => new ControlFlowGraphBuilderFactory().Create().Build(methodBody);
    }

    private sealed class Instructions : IReachabilityInstructionAnalyzer
    {
        public ReachabilityInstructionRequest? Request { get; private set; }

        public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
        {
            Request = request;
            return Facts();
        }
    }

    private sealed class Partitioner : ITypeSwitchPartitioner
    {
        public TypeSwitchPartition? Partition(ControlFlowGraph graph) => null;
    }
}
