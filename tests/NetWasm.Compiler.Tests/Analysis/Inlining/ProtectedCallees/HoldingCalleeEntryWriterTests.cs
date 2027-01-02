// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

public sealed class HoldingCalleeEntryWriterTests
{
    private static readonly CalleeLocals Locals = new(3, 4);

    // The last held value is on top of the stack.
    [Fact]
    public void TheHeldValuesAreStoredAfterTheArguments()
    {
        var output = ExpansionShapes.Output();
        var call = ExpansionShapes.Inlined(Callee(0)) with { Held = new(6, [Point, Integer]) };

        Assert.Equal(Locals, new HoldingCalleeEntryWriter(new Entry(CilOperation.Pop)).Write(call, output));

        Assert.Equal(
            [
                ExpansionShapes.Made(CilOperation.Pop), ExpansionShapes.Made(CilOperation.StoreLocal, Local(7)),
                ExpansionShapes.Made(CilOperation.StoreLocal, Local(6)),
            ],
            ExpansionShapes.Written(output));
    }

    // Only a callee that starts with a try block and enters with nothing to do needs a place to branch to.
    [Theory]
    [InlineData(0, false, true)]
    [InlineData(0, true, false)]
    [InlineData(1, false, false)]
    public void ANopStandsBeforeATryBlockTheCalleeStartsWith(int tryOffset, bool enters, bool nop)
    {
        var output = ExpansionShapes.Output();
        output.Add(I(9, CilOperation.Return));

        new HoldingCalleeEntryWriter(new Entry(enters ? CilOperation.Pop : null)).Write(ExpansionShapes.Inlined(Callee(tryOffset)), output);

        Assert.Equal(nop ? [ExpansionShapes.Made(CilOperation.Nop)] : enters ? [ExpansionShapes.Made(CilOperation.Pop)] : [],
            ExpansionShapes.Written(output)[1..]);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var writer = new HoldingCalleeEntryWriter(new Entry(null));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, ExpansionShapes.Output()));
        Assert.Throws<ArgumentNullException>(() => writer.Write(ExpansionShapes.Inlined(Callee(0)), null!));
    }

    private static ManagedInliningPlan Callee(int tryOffset) => Plan(Instance("Callee", true),
        Body([], [I(0, CilOperation.Nop), I(1, CilOperation.Leave, Target(3)), I(2, CilOperation.EndFinally), I(3, CilOperation.Return)]) with
        { ExceptionRegions = [new(CilExceptionRegionKind.Finally, tryOffset, 2 - tryOffset, 2, 1, null, null)] });

    private sealed class Entry(CilOperation? writes) : ICalleeEntryWriter
    {
        public CalleeLocals Write(InlinedCall call, InliningOutput output)
        {
            if (writes is { } operation) output.Add(call.Synthesize(operation, new CilOperand.None()));
            return Locals;
        }
    }
}
