// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.CalleeFacts;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class ReachableMethodAnalyzerComposedTests
{
    // The specializer validates the original method itself, before folding anything.
    [Fact]
    public void AnalyzerStopsAtAnInvalidSpecializedBody()
    {
        var managed = ValidationTestData.ManagedMethodBody();
        var failure = new CompilerException(new(DiagnosticCode.InvalidCil, "invalid original body"));
        var specializer = new RecordingSpecializer();
        var optimizer = new IdentityOptimizer(true);
        var instructions = new RecordingInstructionAnalyzer();
        var graphs = new RecordingGraphBuilder();
        var analyzer = ReachableMethodAnalyzerComposition.Create(
            new FixedMethodBodyReader(managed.Body),
            new UnusedTypeRepository(), new UnusedFieldRepository(), new UnusedMethodRepository(),
            specializer, optimizer, new RecordingProofs(), new MarkingArrayStores(), new NoExceptionDiscovery(),
            new FixedStackValidatorFactory(new RejectingStackValidator(failure)), graphs, instructions, new NoTypeSwitches(), MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), new UnusedTypeRepository(), new UnusedFieldRepository()), new NoMethodItems());

        var exception = Assert.Throws<CompilerException>(() => analyzer.Analyze(new(managed.Method)));

        Assert.Same(failure, exception);
        Assert.Same(managed.Method, specializer.ObservedMethod);
        Assert.Equal(0, optimizer.Calls);
        Assert.False(instructions.Called);
        Assert.Equal(1, graphs.Calls);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void AnalyzerReturnsValidatedManagedBodiesAndInstructionFacts(
        bool rewritten, bool optimizerChanges, bool specializerChanges)
    {
        var assembly = new AssemblyIdentity("in-memory");
        var method = new MethodDefinitionModel(
            new EntityKey(assembly, 2),
            new EntityKey(assembly, 1),
            "Run",
            true,
            MethodSignatureModel.Create(CliValueKind.Void),
            1);
        var body = new CilMethodBody(
            method,
            1,
            [],
            [
                new CilInstruction(0, 1, CilOperation.Leave, new CilOperand.BranchTarget(2)),
                new CilInstruction(1, 2, CilOperation.Leave, new CilOperand.BranchTarget(2)),
                new CilInstruction(2, 3, CilOperation.Return, new CilOperand.None()),
            ])
        {
            ExceptionRegions =
            [
                new CilExceptionRegion(
                    CilExceptionRegionKind.Catch,
                    0,
                    1,
                    1,
                    1,
                    new EntityKey(assembly, 90),
                    null),
            ],
        };
        var instructionAnalyzer = new RecordingInstructionAnalyzer();
        var graphBuilder = new RecordingGraphBuilder();
        var specializer = new RecordingSpecializer(specializerChanges);
        var optimizer = new IdentityOptimizer(optimizerChanges);
        var proofs = new RecordingProofs();
        var stores = new MarkingArrayStores();
        var discovery = new RecordingExceptionDiscovery();
        var analyzer = ReachableMethodAnalyzerComposition.Create(
            new FixedMethodBodyReader(body),
            new UnusedTypeRepository(),
            new UnusedFieldRepository(),
            new UnusedMethodRepository(),
            specializer,
            optimizer,
            proofs,
            stores,
            discovery,
            new FixedStackValidatorFactory(),
            graphBuilder,
            instructionAnalyzer,
            new NoTypeSwitches(), MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), new UnusedTypeRepository(), new UnusedFieldRepository()), new NoMethodItems());
        var request = new ReachableMethodRequest(
            new MethodInstanceModel(
                method,
                CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false),
                [],
                method.Signature));
        if (rewritten)
        {
            request = request with { RewrittenBody = body with { MethodInstance = request.Method } };
        }

        var result = analyzer.Analyze(request);

        Assert.Same(request.Method, result.Body.Method);
        Assert.Same(request.Method, result.Body.Body.MethodInstance);
        if (rewritten)
        {
            Assert.Null(specializer.ObservedMethod);
            Assert.Same(request.RewrittenBody, result.Body.Body);
            Assert.Equal(0, optimizer.Calls);
            // A rewritten body was optimized before its rewrite; only its integer check proof is found again.
            Assert.Same(request.RewrittenBody, proofs.Rewritten);
        }
        else
        {
            Assert.Same(request.Method, specializer.ObservedMethod);
            Assert.Equal(1, optimizer.Calls);
            Assert.Null(proofs.Rewritten);
        }
        Assert.Same(graphBuilder.Graph, result.Body.ControlFlow.Graph);
        // The specialized body is validated once; an optimized one again.
        var optimized = !rewritten && optimizerChanges ? 1 : 0;
        Assert.Equal(1 + optimized, graphBuilder.Calls);
        Assert.Equal(1 + optimized + (!rewritten && specializerChanges ? 1 : 0), result.Body.Body.MaxStack);
        Assert.Contains(new EntityKey(assembly, 90), result.CatchTypes);
        Assert.True(instructionAnalyzer.Called);
        // The final body's exact stores are found on its own entry stacks, and only exception discovery sees the proof.
        Assert.Same(result.Body.Body, stores.Received);
        Assert.Same(result.Body.ControlFlow.InstructionEntryStacks, stores.EntryStacks);
        Assert.NotEmpty(discovery.Bodies);
        Assert.All(discovery.Bodies, discovered => Assert.Same(stores.Proved, discovered));
        Assert.Null(result.Body.Body.ArrayStoreProof);
    }

    // A body a whole-program reduction asks to optimize again reaches the optimizer without its first optimization's
    // proofs, as the rules that renumber instructions run only on a body without them. One the reduction does not ask
    // to optimize again plans its proofs again, with them in place.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABodyOptimizedAgainDropsItsFirstOptimizationsProofs(bool optimizesAgain)
    {
        var assembly = new AssemblyIdentity("in-memory");
        var method = new MethodDefinitionModel(new EntityKey(assembly, 2), new EntityKey(assembly, 1), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        ImmutableArray<CilInstruction> instructions = [new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())];
        var body = new CilMethodBody(method, 1, [], instructions)
        {
            ArrayBoundsProof = new(instructions, [], [], [0]),
            IntegerCheckProof = new(instructions, [0], []),
            ArrayStoreProof = new(instructions, [0]),
            OptimizesAgain = optimizesAgain,
        };
        var optimizer = new IdentityOptimizer(changes: false);
        var proofs = new RecordingProofs();
        var analyzer = ReachableMethodAnalyzerComposition.Create(
            new FixedMethodBodyReader(body),
            new UnusedTypeRepository(),
            new UnusedFieldRepository(),
            new UnusedMethodRepository(),
            new RecordingSpecializer(),
            optimizer,
            proofs,
            new MarkingArrayStores(),
            new NoExceptionDiscovery(),
            new FixedStackValidatorFactory(),
            new RecordingGraphBuilder(),
            new RecordingInstructionAnalyzer(),
            new NoTypeSwitches(), MethodContributionComposition.CreateFingerprinter(PatchAppendPolicy.Nothing, new NoReplaceableMethods(), new CallerViewFingerprinter([]), new UnusedTypeRepository(), new UnusedFieldRepository()), new NoMethodItems());
        var request = new ReachableMethodRequest(new MethodInstanceModel(
            method, CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false), [], method.Signature));
        request = request with { RewrittenBody = body with { MethodInstance = request.Method } };

        analyzer.Analyze(request);

        if (optimizesAgain)
        {
            Assert.Equal(1, optimizer.Calls);
            Assert.Null(proofs.Rewritten);
            Assert.True(optimizer.Received is { ArrayBoundsProof: null, IntegerCheckProof: null, ArrayStoreProof: null });
        }
        else
        {
            Assert.Equal(0, optimizer.Calls);
            Assert.Same(request.RewrittenBody, proofs.Rewritten);
        }
    }

    private sealed class FixedMethodBodyReader(CilMethodBody body) : IMethodBodyReader
    {
        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => body;

        public CilMethodBody ReadMethodBody(MethodInstanceModel method) => body;
    }

    private sealed class RecordingSpecializer(bool changes = false) : IMethodSpecializer
    {
        public MethodInstanceModel? ObservedMethod { get; private set; }

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            ObservedMethod = body.MethodInstance;
            return changes ? body with { MaxStack = body.MaxStack + 1 } : body;
        }
    }

    private sealed class IdentityOptimizer(bool changes) : IManagedMethodOptimizer
    {
        public int Calls { get; private set; }
        public CilMethodBody? Received { get; private set; }
        public CilMethodBody Optimize(ManagedMethodBody method)
        {
            Calls++;
            Received = method.Body;
            return changes ? method.Body with { MaxStack = method.Body.MaxStack + 1 } : method.Body;
        }
    }

    private sealed class RecordingProofs : IMethodBodyProver
    {
        public CilMethodBody? Rewritten { get; private set; }
        public CilMethodBody Prove(CilMethodBody body) => Rewritten = body;
    }

    // Answers with a body of its own.
    private sealed class MarkingArrayStores : IArrayStoreProver
    {
        public CilMethodBody? Received { get; private set; }
        public IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>? EntryStacks { get; private set; }
        public CilMethodBody? Proved { get; private set; }

        public CilMethodBody Prove(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks)
        {
            (Received, EntryStacks) = (body, instructionEntryStacks);
            return Proved = body with { ArrayStoreProof = new(body.Instructions, [0]) };
        }
    }

    private sealed class RecordingExceptionDiscovery : IImplicitExceptionDiscovery
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction)
        {
            Bodies.Add(body);
            return [];
        }
    }

    private sealed class NoExceptionDiscovery : IImplicitExceptionDiscovery
    {
        public ImmutableArray<ReachabilityExceptionRequirement> Discover(CilMethodBody body, CilInstruction instruction) =>
            ImmutableArray<ReachabilityExceptionRequirement>.Empty;
    }

    private sealed class RecordingInstructionAnalyzer : IReachabilityInstructionAnalyzer
    {
        public bool Called { get; private set; }

        public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
        {
            Called = true;
            return new([], [], [], [], [], [], [], [], [], [], []);
        }
    }

    private sealed class RecordingGraphBuilder : IControlFlowGraphBuilder
    {
        public ControlFlowGraph? Graph { get; private set; }
        public int Calls { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Calls++;
            return Graph = new ControlFlowGraphBuilderFactory().Create().Build(methodBody);
        }
    }

    private sealed class FixedStackValidatorFactory(ITypedStackValidator? validator = null) : ITypedStackValidatorFactory
    {
        public ITypedStackValidator Create(
            ITypeRepository types,
            IFieldRepository fields,
            IMethodRepository methods) => validator ?? new FixedStackValidator();
    }

    private sealed class RejectingStackValidator(CompilerException failure) : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => throw failure;
    }

    private sealed class FixedStackValidator : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            new(
                graph,
                graph.Blocks.ToImmutableDictionary(
                    block => block.Index,
                    _ => ImmutableArray<CliValueKind>.Empty),
                graph.Blocks.SelectMany(block => block.Instructions)
                    .ToImmutableDictionary(
                        instruction => instruction.Offset,
                        _ => ImmutableArray<CliValueKind>.Empty));
    }

    private sealed class UnusedTypeRepository : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedFieldRepository : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            throw new InvalidOperationException();
    }

    private sealed class UnusedMethodRepository : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) =>
            throw new InvalidOperationException();
    }

    private sealed class NoTypeSwitches : NetWasm.Compiler.Analysis.TypeSwitches.ITypeSwitchPartitioner
    {
        public NetWasm.Compiler.Analysis.TypeSwitches.TypeSwitchPartition? Partition(NetWasm.Compiler.ControlFlow.ControlFlowGraph graph) => null;
    }
}
