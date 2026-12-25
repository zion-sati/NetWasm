// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Tests.Analysis;

using static Constants.ConstantRewriteTestSupport;

// One factory per proof pass maps the optimization settings to it, for the optimizer's pipeline and for a reduced
// body's proof chain alike.
public sealed class ProofPassFactoryTests
{
    private static readonly WasmOptimizationSettings Disabled = new(NetWasm.Compiler.ComponentModel.FinalWasmOptimization.O0,
        ManagedOptimizationMode.Development, WasmInlineAnnotationSelection.Preserve, WasmInlineAnnotationSelection.Preserve);

    private static readonly WasmOptimizationSettings Enabled = Disabled with
    {
        ArrayBoundsCheckElimination = ArrayBoundsCheckEliminationPolicy.Conservative,
        NewObjectNullCheckElimination = NewObjectNullCheckEliminationPolicy.ConstructedObjects,
        IntegerCheckElimination = IntegerCheckEliminationPolicy.ProvenRanges,
    };

    private static readonly ArrayLoopNonZeroReadServices Reads =
        new(new MethodFacts(), NoRuntimeIntrinsics.Instance, new Arrays.ElementRangeFixture.Methods());

    [Fact]
    public void EachFactoryCreatesItsPass()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = Stacks();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var calls = new MethodFacts();

        Assert.IsType<ArrayBoundsCheckEliminator>(new ArrayBoundsCheckEliminatorFactory().Create(graphs, stacks, dominance, NoRuntimeIntrinsics.Instance, Enabled, Reads));
        Assert.IsType<RepeatedArrayAccessEliminator>(new RepeatedArrayAccessEliminatorFactory().Create(graphs, stacks, dominance, calls, Effects(calls), NoVersionMarks.Instance, Enabled));
        Assert.IsType<ObjectNullCheckEliminator>(
            new ObjectNullCheckEliminatorFactory().Create(graphs, stacks, dominance, calls, calls, Enabled));
        Assert.IsType<IntegerCheckEliminator>(new IntegerCheckEliminatorFactory().Create(graphs, stacks, calls, calls, Enabled));

        Assert.Throws<ArgumentNullException>(() => new ArrayBoundsCheckEliminatorFactory().Create(graphs, stacks, dominance, null!, Enabled, Reads));
        Assert.Throws<ArgumentNullException>(() => new ArrayBoundsCheckEliminatorFactory().Create(graphs, stacks, dominance, NoRuntimeIntrinsics.Instance, null!, Reads));
        Assert.Throws<ArgumentNullException>(() => new ArrayBoundsCheckEliminatorFactory().Create(graphs, stacks, dominance, NoRuntimeIntrinsics.Instance, Enabled, null!));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayAccessEliminatorFactory().Create(graphs, stacks, dominance, calls, Effects(calls), NoVersionMarks.Instance, null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectNullCheckEliminatorFactory().Create(graphs, stacks, dominance, calls, calls, null!));
        Assert.Throws<ArgumentNullException>(() => new IntegerCheckEliminatorFactory().Create(graphs, stacks, calls, calls, null!));
    }

    // A pass its setting disables plans nothing: the bounds pass drops the proof a body carried.
    [Fact]
    public void ADisabledPassPlansNoProof()
    {
        var body = Body(Instruction(0, CilOperation.Return)) with { ArrayBoundsProof = new([], [], [], []) };
        var bounds = new ArrayBoundsCheckEliminatorFactory().Create(
            new ControlFlowGraphBuilderFactory().Create(), Stacks(), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), NoRuntimeIntrinsics.Instance,
            Disabled, Reads);

        Assert.Null(bounds.Rewrite(body).ArrayBoundsProof);
    }

    [Fact]
    public void TheAnalyzerFactoryRejectsMissingCollaborators()
    {
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator());
        var graphs = new ControlFlowGraphBuilderFactory();
        var bounds = new ArrayBoundsCheckEliminatorFactory();
        var repeated = new RepeatedArrayAccessEliminatorFactory();
        var objects = new ObjectNullCheckEliminatorFactory();
        var byRefs = new ByRefNullCheckEliminatorFactory();
        var integers = new IntegerCheckEliminatorFactory();
        var logger = NullLogger<DiagnosticReachableMethodAnalyzer>.Instance;

        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(null!, graphs, bounds, repeated, objects, byRefs, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, null!, bounds, repeated, objects, byRefs, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, null!, repeated, objects, byRefs, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, bounds, null!, objects, byRefs, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, bounds, repeated, null!, byRefs, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, bounds, repeated, objects, null!, integers, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, bounds, repeated, objects, byRefs, null!, logger));
        Assert.Throws<ArgumentNullException>(() => new ReachableMethodAnalyzerFactory(stacks, graphs, bounds, repeated, objects, byRefs, integers, null!));
    }

    private static ITypedStackValidator Stacks() =>
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new MethodFacts(), new MethodFacts(), new MethodFacts());

    private static FieldLoadEffectsFactory Effects(MethodFacts calls) =>
        new(calls, new PureMathCallClassifier(), NoVersionMarks.Instance, calls, new FieldStorageClassifier(), FieldStoreFixtures.Places(calls, calls),
            FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder());
}
