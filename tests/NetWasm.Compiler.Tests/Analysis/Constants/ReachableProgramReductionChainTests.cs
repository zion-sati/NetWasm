// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class ReachableProgramReductionChainTests
{
    private static readonly ImmutableDictionary<string, CilMethodBody> Nothing = ImmutableDictionary<string, CilMethodBody>.Empty;

    [Fact]
    public void RejectsMissingInputsBeforeCallingAnyReducer()
    {
        Assert.Throws<ArgumentNullException>("newReferences", () => new ReachableProgramReductionChain(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new ReachableProgramReductionChain(new NewReferenceDetector(), null!, []));
        Assert.Throws<ArgumentNullException>(() => new ReachableProgramReductionChain(new NewReferenceDetector(), [], null!));
        Assert.Throws<ArgumentException>(() => new ReachableProgramReductionChain(new NewReferenceDetector(), [null!], []));
        Assert.Throws<ArgumentException>(() => new ReachableProgramReductionChain(new NewReferenceDetector(), [], [null!]));
        var reducer = new RecordingReducer(Nothing);
        var chain = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [reducer], [reducer]));
        var program = ConstantArgumentProgramReducerTests.Program(ConstantArgumentProgramReducerTests.Managed());

        Assert.Throws<ArgumentNullException>(() => chain.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => chain.Reduce(program, null!));
        Assert.Equal(0, reducer.Calls);
        Assert.Empty(AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [])).Reduce(program, ReachabilityRoots.Empty));
    }

    // A reduction that reaches new code ends the round, before any optimization, so the caller can rebuild the facts
    // the optimizations read.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGrowingReductionStopsTheRoundAtItsFirstChange(bool changes)
    {
        var method = ConstantArgumentProgramReducerTests.Managed();
        var program = ConstantArgumentProgramReducerTests.Program(method);
        var result = changes ? Nothing.Add(method.Method.CanonicalName, method.Body) : Nothing;
        var first = new RecordingReducer(Nothing);
        var second = new RecordingReducer(result);
        var third = new RecordingReducer(Nothing);
        var optimization = new RecordingReducer(Nothing);
        var chain = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [first, second, third], [optimization]));

        Assert.Equal(result, chain.Reduce(program, ReachabilityRoots.Empty));
        Assert.Equal(1, first.Calls);
        Assert.Equal(1, second.Calls);
        Assert.Equal(changes ? 0 : 1, third.Calls);
        Assert.Equal(changes ? 0 : 1, optimization.Calls);
    }

    // Optimizations that change different methods, reaching nothing new, share one round.
    [Fact]
    public void OptimizationsOfDifferentMethodsShareARound()
    {
        var (program, one, two) = TwoMethods();
        var first = new RecordingReducer(Nothing.Add(Name(one), Folded()));
        var second = new RecordingReducer(Nothing.Add(Name(two), Folded()));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal([Name(one), Name(two)], merged.Keys.Order(StringComparer.Ordinal));
    }

    // The optimizations run side by side: each of these waits until both have started, which a round running them in
    // turn never lets happen. Their changes are still merged in their order.
    [Fact]
    public void OptimizationsRunSideBySideAndMergeInOrder()
    {
        if (Environment.ProcessorCount == 1) return;
        var (program, one, two) = TwoMethods();
        using var bothStarted = new CountdownEvent(2);
        var first = new WaitingReducer(bothStarted, Nothing.Add(Name(one), Folded()));
        var second = new WaitingReducer(bothStarted, Nothing.Add(Name(two), Folded()));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.True(first.SawBoth && second.SawBoth);
        Assert.Equal([Name(one), Name(two)], merged.Keys.Order(StringComparer.Ordinal));
    }

    // A later optimization's change to a method an earlier one changed waits for the next round, which sees the
    // earlier change.
    [Fact]
    public void AMethodTwoOptimizationsChangeTakesTheFirstChange()
    {
        var (program, one, _) = TwoMethods();
        var earlier = Folded(1);
        var first = new RecordingReducer(Nothing.Add(Name(one), earlier));
        var second = new RecordingReducer(Nothing.Add(Name(one), Folded(2)));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Same(earlier, Assert.Single(merged).Value);
    }

    // A later change that calls something its old body did not, or calls it more often, could reach code the round's
    // facts did not see, so it waits for the rebuilt program.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALaterChangeThatReachesSomethingNewWaits(bool callsTwice)
    {
        var (program, one, two) = TwoMethods(callInSecond: callsTwice);
        var first = new RecordingReducer(Nothing.Add(Name(one), Folded()));
        var second = new RecordingReducer(Nothing.Add(Name(two), callsTwice ? Calls(2) : Calls(1)));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(Name(one), Assert.Single(merged).Key);
    }

    // So does one that reads a field, tests a type or copies an array's data where its old body did not.
    [Theory]
    [MemberData(nameof(NewReferences))]
    public void ALaterChangeThatNamesSomethingNewWaits(CilOperation operation, CilOperand operand)
    {
        var (program, one, two) = TwoMethods();
        var first = new RecordingReducer(Nothing.Add(Name(one), Folded()));
        var second = new RecordingReducer(Nothing.Add(Name(two), Body(Instruction(0, operation, operand), Instruction(1, CilOperation.Return))));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(Name(one), Assert.Single(merged).Key);
    }

    public static TheoryData<CilOperation, CilOperand> NewReferences()
    {
        var number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var assembly = new AssemblyIdentity("Fields");
        var field = new FieldInstanceModel(new(new(assembly, 0x04000001), new(assembly, 0x02000001), "Value", number, true), number, number);
        return new()
        {
            { CilOperation.LoadStaticField, new CilOperand.FieldInstance(field) },
            { CilOperation.GetObjectType, new CilOperand.ExactType(number) },
            { CilOperation.InitializeArrayData, new CilOperand.ArrayInitializerData(field) },
        };
    }

    // A later change that keeps the calls its old body made shares the round.
    [Fact]
    public void ALaterChangeThatKeepsItsCallsSharesTheRound()
    {
        var (program, one, two) = TwoMethods(callInSecond: true);
        var first = new RecordingReducer(Nothing.Add(Name(one), Folded()));
        var second = new RecordingReducer(Nothing.Add(Name(two), Calls(1)));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(2, merged.Count);
    }

    // The first optimization's changes are taken whole, as a round's always were; when one of them reaches something
    // new, the round ends with them, and a change to a method the program does not hold never shares a round.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFirstChangeThatReachesSomethingNewEndsTheRound(bool unknownMethod)
    {
        var (program, one, two) = TwoMethods();
        var first = new RecordingReducer(Nothing.Add(unknownMethod ? "Unknown::Method" : Name(one), unknownMethod ? Folded() : Calls(1)));
        var second = new RecordingReducer(Nothing.Add(Name(two), Folded()));

        var merged = AsReducer(new ReachableProgramReductionChain(new NewReferenceDetector(), [], [first, second])).Reduce(program, ReachabilityRoots.Empty);

        Assert.Equal(unknownMethod ? "Unknown::Method" : Name(one), Assert.Single(merged).Key);
        Assert.Equal(1, second.Calls);
    }

    private static (ReachableProgram Program, ManagedMethodBody One, ManagedMethodBody Two) TwoMethods(bool callInSecond = false)
    {
        var one = ConstantArgumentProgramReducerTests.Managed(1);
        var two = ConstantArgumentProgramReducerTests.Managed(2);
        if (callInSecond)
        {
            var graph = new ControlFlowGraphBuilderFactory().Create().Build(Calls(1, two.Method));
            two = new(two.Method, new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty,
                ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
        }
        return (new(null,
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(one.Method.Definition.Key, one).Add(two.Method.Definition.Key, two).ToProgramDictionary(),
            [], [], [], [], [], [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []), one, two);
    }

    private static string Name(ManagedMethodBody method) => method.Method.CanonicalName;

    private static CilMethodBody Folded(int value = 1) =>
        Body(Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(value)), Instruction(1, CilOperation.Return));

    private static CilMethodBody Calls(int times, MethodInstanceModel? owner = null)
    {
        var instructions = new List<CilInstruction>();
        for (var call = 0; call < times; call++)
        {
            instructions.Add(Instruction(instructions.Count, CilOperation.Call, new CilOperand.MethodInstance(Method(9))));
            instructions.Add(Instruction(instructions.Count, CilOperation.Pop));
        }
        instructions.Add(Instruction(instructions.Count, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
        instructions.Add(Instruction(instructions.Count, CilOperation.Return));
        return owner is null
            ? Body([.. instructions])
            : new(owner.Definition, 4, [CliValueKind.I4], [.. instructions]) { MethodInstance = owner };
    }

    private static IReachableProgramReducer AsReducer(IReachableProgramReducer reducer) => reducer;

    private sealed class WaitingReducer(CountdownEvent started, ImmutableDictionary<string, CilMethodBody> result)
        : IReachableProgramReducer
    {
        public bool SawBoth { get; private set; }

        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            started.Signal();
            SawBoth = started.Wait(TimeSpan.FromMinutes(10));
            return result;
        }
    }

    private sealed class RecordingReducer(ImmutableDictionary<string, CilMethodBody> result) : IReachableProgramReducer
    {
        public int Calls { get; private set; }
        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
        {
            Calls++;
            return result;
        }
    }
}
