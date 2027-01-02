// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Entries;

// What an iterator method that loops over another sequence is once its object is gone: each round of the consumer's loop
// enters the protected block, tests the state there, and goes on where the last round left.
internal static class SequenceMachines
{
    // What the run did, one digit an effect: ones for elements, hundreds for the sequence disposed by the iterator, ten
    // thousands for the consumer's finally.
    public const int Log = 0;
    public const int State = 1;
    public const int Index = 2;
    public const int Got = 3;

    public static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    public static readonly NonThrowingInstructionClassifier Quiet = new();
    public static readonly ControlFlowDominanceAnalyzer Dominance = new(new DominatorTreeBuilder());

    public static ITypedStackValidator Stacks()
    {
        var program = new IntegerCode.EmptyProgram();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
    }

    public static RegionPartFinder Parts() => new(new ExceptionalDominanceAnalyzer(new DominatorTreeBuilder()), Quiet);

    public static RegionEntrySplitPlanner Planner(int growth = 64) => new(new EntryTestFinder(Quiet), Parts(), Stacks(), growth);

    public static RegionSplitWriter Writer()
    {
        var targets = new SplitTargetReader();
        return new(new RegionPartWriter(targets), new KeptBlockWriter(targets), new SplitRegionReader(), new CodeLabelResolver());
    }

    // Counts to `a`. Making the sequence throws where b is 0, its element c throws, and the consumer throws on element d.
    // The fault handler disposes the sequence where the state says it is open, or always counts itself.
    public static CilMethodBody Count(CilExceptionRegionKind kind = CilExceptionRegionKind.Fault, bool consumerFinally = false,
        bool countsEveryFault = false, int consumerThrowsAt = -5)
    {
        var code = new IntegerCode().Op(CilOperation.Nop).Label("consumer").Ld(0).Store(State).Label("next").Op(CilOperation.Nop)
            .Label("try").Load(State).Go(CilOperation.BranchIfFalse, "start")
            .Load(State).Ld(1).Go(CilOperation.BranchIfEqual, "resume")
            .Ld(0).Store(Got).Go(CilOperation.Leave, "got")
            .Label("start").Ld(-1).Store(State).Ld(1).Arg(1).Op(CilOperation.Divide).Op(CilOperation.Pop).Ld(-3).Store(State).Go(CilOperation.Branch, "test")
            .Label("resume").Ld(-3).Store(State)
            .Label("test").Load(Index).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Ld(1).Load(Index).Arg(2).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop)
            .Load(Index).Ld(1).Op(CilOperation.Add).Store(Index).Ld(1).Store(State).Ld(1).Store(Got).Go(CilOperation.Leave, "got")
            .Label("done").Ld(-1).Store(State).Add(Log, 100).Ld(0).Store(Got).Go(CilOperation.Leave, "got")
            .Label("fault");
        if (countsEveryFault) code.Add(Log, 1000);
        code.Load(State).Ld(-3).Go(CilOperation.BranchIfNotEqual, "handled").Add(Log, 100).Label("handled").Op(CilOperation.EndFinally)
            .Label("got").Load(Got).Go(CilOperation.BranchIfFalse, "end")
            .Ld(1).Load(Index).Ld(consumerThrowsAt).Op(CilOperation.Subtract).Op(CilOperation.Divide).Op(CilOperation.Pop)
            .Add(Log, 1).Go(CilOperation.Branch, "next")
            .Label("end").Go(consumerFinally ? CilOperation.Leave : CilOperation.Branch, "last");
        if (consumerFinally) code.Label("finally").Load(State).Ld(1).Go(CilOperation.BranchIfNotEqual, "disposed").Add(Log, 100).Label("disposed").Add(Log, 10_000).Op(CilOperation.EndFinally);
        code.Label("last").Load(Log).Op(CilOperation.Return);
        return code.Body([.. Enumerable.Repeat(CliValueKind.I4, 4)], code =>
        [
            Region(kind, code, "try", "fault", "got"),
            .. consumerFinally ? [Region(CilExceptionRegionKind.Finally, code, "consumer", "finally", "last")] : Array.Empty<CilExceptionRegion>(),
        ]) with
        { InitializesLocals = true };
    }

    public static IntegerCode Add(this IntegerCode code, int local, int value) => code.Load(local).Ld(value).Op(CilOperation.Add).Store(local);

    public static CilExceptionRegion Region(CilExceptionRegionKind kind, IntegerCode code, string start, string handler, string end) =>
        new(kind, code[start], code[handler] - code[start], code[handler], code[end] - code[handler], null, null);

    // Both are valid and do the same for every length, with nothing thrown, by making the sequence and by each element.
    public static void AssertSame(CilMethodBody body, CilMethodBody rewritten)
    {
        IntegerCode.Validate(body);
        IntegerCode.Validate(rewritten);
        for (var length = 0; length < 4; length++)
        {
            for (var throwing = -1; throwing < 4; throwing++)
            {
                Assert.Equal(IntegerCode.Run(body, length, 1, throwing), IntegerCode.Run(rewritten, length, 1, throwing));
                Assert.Equal(IntegerCode.Run(body, length, 0, throwing), IntegerCode.Run(rewritten, length, 0, throwing));
            }
        }
    }

    // How often the state is read, which is always to test it.
    public static int Tests(CilMethodBody body) => body.Instructions.Count(static instruction =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: State } });
}
