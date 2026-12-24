// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefLoopCopyWriterTests
{
    // The loop leaves early for its return at 21 where local 1 is not 0; its back edge is 19, its condition 17.
    private static readonly ImmutableArray<CilInstruction> Code = Loop(
        I(CilOperation.LoadLocal, 1), Jump(CilOperation.BranchIfTrue, 21),
        I(CilOperation.LoadArgument, 0), I(CilOperation.LoadLocal, 0), Call(Add));

    [Fact]
    public void CopiesTheLoopWithItsReadsMarkedAndItsOwnCounter()
    {
        var list = Copy(live: []);

        // After the two instructions already written: the jump to the copy's condition, then the copy from 3.
        Assert.Equal(RenumberedInstructions.Local(18), list[2].Operand);
        Assert.Equal(new CilOperand.Index(2), list[18].Operand);
        Assert.Equal(3, list[3].LineOffset);
        Assert.Same(NonZero, ((CilOperand.MethodInstance)list[10].Operand).Value);
        Assert.Equal(RenumberedInstructions.Local(3), list[20].Operand);
        // Nothing reads the counter past the loop: each way out goes where it went.
        Assert.Equal(new CilOperand.BranchTarget(21), list[6].Operand);
        Assert.Equal(new CilOperand.BranchTarget(20), list[^1].Operand);
        Assert.Equal(22, list.Count);
    }

    [Fact]
    public void HandsTheCounterBackOnTheWayToAnExitThatReadsIt()
    {
        var list = Copy(live: [20, 21]);

        Assert.Equal(RenumberedInstructions.Local(24), list[6].Operand);
        Assert.Equal(
            [(CilOperation.LoadLocal, (CilOperand)new CilOperand.Index(2)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.Branch, new CilOperand.BranchTarget(20)),
                (CilOperation.LoadLocal, new CilOperand.Index(2)), (CilOperation.StoreLocal, new CilOperand.Index(0)),
                (CilOperation.Branch, new CilOperand.BranchTarget(21))],
            list.Skip(21).Select(static instruction => (instruction.Operation, instruction.Operand)));
    }

    [Fact]
    public void RequiresItsMethods() => Assert.Throws<ArgumentNullException>(() => new ByRefLoopCopyWriter(null!));

    private static List<CilInstruction> Copy(HashSet<int> live)
    {
        List<CilInstruction> list = [I(CilOperation.Nop), I(CilOperation.Nop)];
        var body = Body(Code, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4);
        new ByRefLoopCopyWriter(new Methods()).Write(list, body,
            new(3, 17, 19, Counted(Code), [], [new(7, 9, null, 0)], []), 2, live, Indices(body));
        return list;
    }
}
