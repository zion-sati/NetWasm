// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// How the finite loop prover's time grows with a self tail call's arguments. Run(a0, ..., ak) tests each argument
// against zero on its own exit and then calls itself with each less two: every exit reads its argument's step, and the
// step is no unit, so every exit is tried and none proves the loop. The arguments are computed and then stored right to
// left, so a step found by walking back from its store passes every later argument's computation and store, which the
// k exits together make k squared; the prover asks the body's producer table, which one walk fills. Timed; excluded from
// normal runs.
public sealed class FiniteLoopProverScalingTests(ITestOutputHelper output)
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    // Four times the arguments is four times the work for a linear prover and sixteen for a quadratic one; the time may
    // grow by four and a margin for noise.
    [Fact]
    [Trait("Category", "Performance")]
    public void TimeGrowsWithTheArgumentsTested()
    {
        var (narrow, wide) = (TailCall(2000), TailCall(8000));
        var (narrowBest, wideBest) = (double.MaxValue, double.MaxValue);
        for (var run = 0; run < 5; run++)
        {
            narrowBest = Math.Min(narrowBest, Time(narrow));
            wideBest = Math.Min(wideBest, Time(wide));
        }
        output.WriteLine($"2000 arguments: {narrowBest:F1} ms; 8000 arguments: {wideBest:F1} ms");

        Assert.True(wideBest < 8 * narrowBest, $"8000 arguments took {wideBest:F1} ms, 2000 {narrowBest:F1} ms");
    }

    // One proof from a fresh producer table, so each run fills it again.
    private static double Time((LoopMethod Method, NaturalLoop Loop, StackDictionary Stacks) call)
    {
        var method = call.Method with { Producers = new StackSlotProducers(call.Method.Body, call.Stacks) };
        var watch = Stopwatch.StartNew();
        var finishes = Prover().Finishes(method, call.Loop, new NoRanges());
        var elapsed = watch.Elapsed.TotalMilliseconds;
        Assert.False(finishes);
        return elapsed;
    }

    private static (LoopMethod Method, NaturalLoop Loop, StackDictionary Stacks) TailCall(int arguments)
    {
        var code = new CilBuilder().Label("start");
        for (var argument = 0; argument < arguments; argument++)
        {
            code = code.Local(CilOperation.LoadArgument, argument).Branch(CilOperation.BranchIfFalse, "done");
        }
        for (var argument = 0; argument < arguments; argument++)
        {
            code = code.Local(CilOperation.LoadArgument, argument).Op(CilOperation.LoadInt32, 2).Op(CilOperation.Subtract);
        }
        for (var argument = arguments - 1; argument >= 0; argument--)
        {
            code = code.Local(CilOperation.StoreArgument, argument);
        }
        code = code.Branch(CilOperation.Branch, "start").Label("done").Op(CilOperation.LoadInt32, 0).Return();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, [.. Enumerable.Repeat(CliValueKind.I4, arguments)]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        var body = new CilMethodBody(definition, arguments + 1, [], code.Build()) { LocalSignatureTypes = [] };
        var method = LoopFixture.Method(body);
        return (method, LoopFixture.Loop(method), LoopFixture.Stacks(method));
    }

    // The prover with the readers the optimizer gives it.
    private static FiniteLoopProver Prover()
    {
        var constants = new IntegerConstantReader();
        var operands = new OperandPairReader(constants);
        var slots = new SlotAccessReader();
        return new FiniteLoopProver(new LoopWriteSummarizer(slots), new LoopExitTestReader(operands),
            new CounterStepReader(operands, constants, slots), constants, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader()));
    }

    // No test here asks for a range: each is a test against zero.
    private sealed class NoRanges : IComparedValueRanges
    {
        public (IntegerRange Left, IntegerRange Right)? Find(int index) => throw new InvalidOperationException();
    }
}
