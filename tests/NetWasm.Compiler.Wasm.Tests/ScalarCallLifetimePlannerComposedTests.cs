// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ScalarCallLifetimePlannerComposedTests
{
    private static readonly EntityKey Called = new(new("floating-lifetime-tests"), 0x06000002);
    private static readonly EntityKey Intrinsic = new(new("floating-lifetime-tests"), 0x06000003);

    // BitOperations.TrailingZeroCount is one instruction: kept in memory around it, a value would cost the method a frame.
    [Fact]
    public void TheCompilersPlannerCountsNoIntrinsicAsACall()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRuntimeIntrinsicRegistry>(new Intrinsics());
        using var provider = services.AddScalarCallPreservation().BuildServiceProvider();

        var plan = provider.GetRequiredService<IScalarCallLifetimePlanner>().Plan(
            Create(CliValueKind.I8, [(CilOperation.Call, new CilOperand.Entity(Intrinsic))]).Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([11], plan.CallLocals.Keys);
    }

    [Theory]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    [InlineData(CliValueKind.I8)]
    public void PreservesLoopProducedLocalAcrossLaterCallIncludingZeroTripPath(CliValueKind kind)
    {
        var fixture = Create(kind);
        var planner = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance);

        var plan = planner.Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([0], plan.CallLocals[10].ToArray());
        Assert.Single(plan.CallLocals);
        Assert.Equal(1, fixture.Graphs.Calls);
        Assert.Equal(1, fixture.Loops.Calls);
        Assert.Same(fixture.Method.Header.Method, fixture.Graphs.Observed!.Method);
        Assert.Equal(fixture.Method.Header.LocalSignatureTypes, fixture.Graphs.Observed.LocalSignatureTypes);
    }

    // No floating-point register keeps its value across a call, and some integer registers do.
    [Theory]
    [InlineData(CliValueKind.F4, true)]
    [InlineData(CliValueKind.F8, true)]
    [InlineData(CliValueKind.I8, false)]
    public void TheFloatingPointPolicyPreservesNoInteger(CliValueKind kind, bool preserved)
    {
        var fixture = Create(kind);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.FloatingPoint);

        Assert.Equal(preserved ? [10] : [], plan.CallLocals.Keys);
    }

    [Fact]
    public void OutsideAssignmentKillsLoopDefinitionBeforeCall()
    {
        var fixture = Create(CliValueKind.F8,
            [(CilOperation.LoadFloat64, new CilOperand.None()),
             (CilOperation.StoreLocal, new CilOperand.Index(0))]);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
    }

    [Fact]
    public void DeadLocalAfterCallDoesNotNeedPreservation()
    {
        var fixture = Create(CliValueKind.F8, readAfterCall: false);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
    }

    [Fact]
    public void AddressExposedLocalIsExcludedBeforeAnalysis()
    {
        var fixture = Create(CliValueKind.F8,
            [(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
             (CilOperation.Pop, new CilOperand.None())]);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
        Assert.Equal(0, fixture.Graphs.Calls);
    }

    [Fact]
    public void Int32LocalIsNotSelected()
    {
        var fixture = Create(CliValueKind.I4);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
        Assert.Equal(0, fixture.Graphs.Calls);
    }

    [Fact]
    public void DisabledPolicyDoesNotAnalyzeBody()
    {
        var fixture = Create(CliValueKind.F8);

        Assert.Same(ScalarCallLifetimePlan.Empty,
            ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance).Plan(fixture.Method, ScalarCallPreservationPolicy.Disabled));
        Assert.Equal(0, fixture.Graphs.Calls);
        Assert.Equal(0, fixture.Loops.Calls);
    }

    [Fact]
    public void ExceptionRegionsAreExcludedBeforeAnalysis()
    {
        var fixture = Create(CliValueKind.F8);
        var group = new StructuredExceptionGroupId(0);
        var method = fixture.Method with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(group, new(group, null, 0, 10, [], [], [], null, null)),
        };

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(method, ScalarCallPreservationPolicy.Conservative).CallLocals);
        Assert.Equal(0, fixture.Graphs.Calls);
    }

    [Fact]
    public void NoNaturalLoopDoesNotSelectCalls()
    {
        var fixture = Create(CliValueKind.F8);
        fixture.Loops.Result = [];

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
    }

    [Fact]
    public void CallWithinLoopIsNotSelected()
    {
        var fixture = Create(CliValueKind.F8, callInsideLoop: true);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance).Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Single(plan.CallLocals);
        Assert.Contains(10, plan.CallLocals.Keys);
        Assert.DoesNotContain(8, plan.CallLocals.Keys);
    }

    [Fact]
    public void RepeatedLaterCallsEachPreserveLiveValue()
    {
        var fixture = Create(CliValueKind.F8,
            [(CilOperation.Call, new CilOperand.None())]);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance).Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([10, 11], plan.CallLocals.Keys.Order().ToArray());
        Assert.All(plan.CallLocals.Values, locals => Assert.Equal([0], locals.ToArray()));
    }

    // An allocation or a runtime check that calls before the method's own call is where the value must already be in
    // memory: preserved there and again at the call.
    [Theory]
    [InlineData(CilOperation.Box)]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.NewArray)]
    [InlineData(CilOperation.CallIndirect)]
    [InlineData(CilOperation.CastClass)]
    [InlineData(CilOperation.IsInstance)]
    [InlineData(CilOperation.UnboxAny)]
    [InlineData(CilOperation.LoadVirtualFunction)]
    public void AnInstructionThatCallsAfterTheLoopIsPreservedAt(CilOperation operation)
    {
        var fixture = Create(CliValueKind.F8, [(operation, new CilOperand.None())]);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([10, 11], plan.CallLocals.Keys.Order().ToArray());
        Assert.All(plan.CallLocals.Values, locals => Assert.Equal([0], locals.ToArray()));
    }

    // The classifier decides what calls: an instruction it rejects is no point, even a call.
    [Fact]
    public void OnlyWhatTheClassifierCallsACallIsPreservedAt()
    {
        var fixture = Create(CliValueKind.F8, [(CilOperation.Box, new CilOperand.None())]);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, new BoxesOnly()).Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([10], plan.CallLocals.Keys.ToArray());
    }

    // A loop value whose only later use is the box's own operand is dead after the box: nothing preserves it there.
    [Fact]
    public void AValueBoxedLastIsNotPreservedAtItsOwnBox()
    {
        var fixture = Create(CliValueKind.F8,
            [(CilOperation.LoadLocal, new CilOperand.Index(0)), (CilOperation.Box, new CilOperand.None()),
             (CilOperation.Pop, new CilOperand.None())],
            readAfterCall: false);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
    }

    // A try that constant branches left unreachable has no exception group but keeps its leave (and its handler's
    // endfinally, endfilter or rethrow); the graph is built without regions, so such a method keeps exact lifetimes and
    // nothing is analyzed. The fixture's graph rejects a handler instruction outside a handler, so a leave stands in.
    [Fact]
    public void AnUnreachableTrysLeaveKeepsExactLifetimes()
    {
        var fixture = Create(CliValueKind.F8, [(CilOperation.Leave, new CilOperand.None())]);

        Assert.Empty(ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative).CallLocals);
        Assert.Equal(0, fixture.Graphs.Calls);
    }

    // Reads and writes of a local that is no candidate leave the live set alone.
    [Fact]
    public void ANonCandidateLocalDoesNotChangeTheSelection()
    {
        var fixture = Create(CliValueKind.F8,
            [(CilOperation.LoadLocal, new CilOperand.Index(1)), (CilOperation.StoreLocal, new CilOperand.Index(1))]);

        var plan = ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance)
            .Plan(fixture.Method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([12], plan.CallLocals.Keys.ToArray());
        Assert.Equal([0], plan.CallLocals[12].ToArray());
    }

    [Fact]
    public void NullContractsFailBeforeAnalysis()
    {
        var fixture = Create(CliValueKind.F8);
        Assert.Throws<ArgumentNullException>(() =>
            ScalarCallLifetimePlannerFactory.Create(null!, fixture.Loops, CallingInstructionClassifier.Instance));
        Assert.Throws<ArgumentNullException>(() =>
            ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, null!, CallingInstructionClassifier.Instance));
        Assert.Throws<ArgumentNullException>(() => ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, null!));
        Assert.Throws<ArgumentNullException>(() =>
            ScalarCallLifetimePlannerFactory.Create(fixture.Graphs, fixture.Loops, CallingInstructionClassifier.Instance).Plan(null!, ScalarCallPreservationPolicy.Conservative));
        Assert.Equal(0, fixture.Graphs.Calls);
    }

    private static Fixture Create(
        CliValueKind kind,
        (CilOperation Operation, CilOperand Operand)[]? beforeCall = null,
        bool readAfterCall = true,
        bool callInsideLoop = false)
    {
        var constant = kind switch
        {
            CliValueKind.F4 => CilOperation.LoadFloat32,
            CliValueKind.F8 => CilOperation.LoadFloat64,
            _ => CilOperation.LoadInt64,
        };
        var operations = new List<(CilOperation Operation, CilOperand Operand)>
        {
            (constant, new CilOperand.None()),
            (CilOperation.StoreLocal, new CilOperand.Index(0)),
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(10)),
            (CilOperation.LoadLocal, new CilOperand.Index(0)),
            (constant, new CilOperand.None()),
            (CilOperation.Add, new CilOperand.None()),
            (CilOperation.StoreLocal, new CilOperand.Index(0)),
            (callInsideLoop ? CilOperation.Call : CilOperation.LoadArgument,
                callInsideLoop ? new CilOperand.None() : new CilOperand.Index(0)),
            (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
        };
        operations.AddRange(beforeCall ?? []);
        operations.Add((CilOperation.Call, new CilOperand.Entity(Called)));
        operations.Add(readAfterCall
            ? (CilOperation.LoadLocal, new CilOperand.Index(0))
            : (constant, new CilOperand.None()));
        operations.Add((CilOperation.Return, new CilOperand.None()));
        var instructions = operations.Select((operation, offset) =>
            new CilInstruction(offset, offset + 1, operation.Operation, operation.Operand)).ToImmutableArray();
        var assembly = new AssemblyIdentity("floating-lifetime-tests");
        var definition = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001),
            "Body", true, MethodSignatureModel.Create(kind, CliValueKind.I4), 1);
        var body = new CilMethodBody(definition, 2, [kind], instructions);
        // Fixture construction only. The planner's collaborators below return
        // frozen in-memory facts, so these tests exercise selection independently.
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var method = new StructuredMethod(new(definition, null, 2, [kind], body.LocalSignatureTypes, instructions),
            new(0), ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            StructuredSequence.Empty, [], ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
        return new(method, new(graph), new());
    }

    private sealed record Fixture(StructuredMethod Method, Graphs Graphs, Loops Loops);

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.StringLength;
            return method == Intrinsic;
        }
    }

    private sealed class BoxesOnly : ICallingInstructionClassifier
    {
        public bool Calls(CilInstruction instruction) => instruction.Operation == CilOperation.Box;
    }

    private sealed class Graphs(ControlFlowGraph graph) : IControlFlowGraphBuilder
    {
        public int Calls { get; private set; }
        public CilMethodBody? Observed { get; private set; }
        public ControlFlowGraph Build(CilMethodBody body)
        {
            Calls++;
            Observed = body;
            return graph;
        }
    }

    private sealed class Loops : IControlFlowNaturalLoopAnalyzer
    {
        public int Calls { get; private set; }
        public ImmutableArray<ImmutableHashSet<int>> Result { get; set; } = [ImmutableHashSet.Create(1)];
        public ImmutableArray<ImmutableHashSet<int>> Analyze(ControlFlowGraph graph, int entry, ImmutableHashSet<int> blocks)
        {
            Calls++;
            Assert.Equal(0, entry);
            Assert.Equal([0, 1, 2], blocks.Order().ToArray());
            return Result;
        }
    }
}
