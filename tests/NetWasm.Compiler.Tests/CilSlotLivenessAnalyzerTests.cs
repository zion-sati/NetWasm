// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A local or argument is live where an instruction starts when some path from there reads it before writing it.
public sealed class CilSlotLivenessAnalyzerTests
{
    // 0 ldc 1; 1 brfalse 5; 2 ldloc.0; 3 pop; 4 br 7; 5 ldc 2; 6 stloc.0; 7 ldloc.0; 8 pop; 9 ret
    private static readonly ImmutableArray<CilInstruction> Join = Body(
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.Branch, new CilOperand.BranchTarget(7)),
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
        (CilOperation.StoreLocal, new CilOperand.Index(0)),
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.Return, new CilOperand.None()));

    // 0 ldc 0; 1 stloc.1; 2 br 6; 3 ldloc.0; 4 pop; 5 nop; 6 ldloc.1; 7 brtrue 3; 8 ret
    private static readonly ImmutableArray<CilInstruction> Loop = Body(
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        (CilOperation.StoreLocal, new CilOperand.Index(1)),
        (CilOperation.Branch, new CilOperand.BranchTarget(6)),
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.Nop, new CilOperand.None()),
        (CilOperation.LoadLocal, new CilOperand.Index(1)),
        (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
        (CilOperation.Return, new CilOperand.None()));

    // 0 ldarg.0; 1 pop; 2 ldc 1; 3 starg.0; 4 ldloc.0; 5 pop; 6 ldarga.1; 7 pop; 8 ret
    private static readonly ImmutableArray<CilInstruction> Arguments = Body(
        (CilOperation.LoadArgument, new CilOperand.Index(0)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
        (CilOperation.StoreArgument, new CilOperand.Index(0)),
        (CilOperation.LoadLocal, new CilOperand.Index(0)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.LoadArgumentAddress, new CilOperand.Index(1)),
        (CilOperation.Pop, new CilOperand.None()),
        (CilOperation.Return, new CilOperand.None()));

    [Theory]
    // Both arms of the join reach the read at 7, but the false arm writes the local first.
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    // Past the body's end nothing reads it.
    [InlineData(20, false)]
    public void ALocalIsLiveWhereAPathReadsItBeforeAWrite(int index, bool live) =>
        Assert.Equal(live, Liveness(Join, (false, 0)).IsLive((false, 0), index));

    [Theory]
    // The loop reads local 0 on every iteration, so it is live throughout it and before it; local 1 is written before
    // the loop and read by its condition.
    [InlineData(0, 0, true)]
    [InlineData(0, 5, true)]
    [InlineData(0, 8, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 2, true)]
    [InlineData(1, 5, true)]
    [InlineData(1, 8, false)]
    public void ALocalTheLoopReadsIsLiveAroundItsBackEdge(int local, int index, bool live) =>
        Assert.Equal(live, Liveness(Loop, (false, 0), (false, 1)).IsLive((false, local), index));

    [Theory]
    // ldarg reads an argument and starg writes it: argument 0 is live only where its read is still ahead. Local 0 is a
    // slot of its own, which the store to argument 0 leaves live up to its read at 4. ldarga reads argument 1.
    [InlineData(true, 0, 0, true)]
    [InlineData(true, 0, 1, false)]
    [InlineData(true, 0, 3, false)]
    [InlineData(false, 0, 0, true)]
    [InlineData(false, 0, 3, true)]
    [InlineData(false, 0, 5, false)]
    [InlineData(true, 1, 0, true)]
    [InlineData(true, 1, 6, true)]
    [InlineData(true, 1, 7, false)]
    public void AnArgumentIsLiveWhereAPathReadsItBeforeAStore(bool argument, int index, int at, bool live) =>
        Assert.Equal(live, Liveness(Arguments, (true, 0), (false, 0), (true, 1)).IsLive((argument, index), at));

    // Every local is stored in turn and then read in the same order, so each store's read is far ahead of it in one block.
    [Fact]
    public void AStoreWhoseReadIsFarAheadInOneBlockIsAnsweredWithoutWalkingToIt()
    {
        const int Locals = 40_000;
        var code = new List<(CilOperation, CilOperand)>();
        for (var local = 0; local < Locals; local++)
        {
            code.Add((CilOperation.LoadInt32, new CilOperand.ConstantI4(local)));
            code.Add((CilOperation.StoreLocal, new CilOperand.Index(local)));
        }
        for (var local = 0; local < Locals; local++)
        {
            code.Add((CilOperation.LoadLocal, new CilOperand.Index(local)));
            code.Add((CilOperation.Pop, new CilOperand.None()));
        }
        code.Add((CilOperation.Return, new CilOperand.None()));
        var body = Body([.. code]);
        var liveness = Liveness(body, [.. Enumerable.Range(0, Locals).Select(static local => (false, local))]);

        var allLiveAfterTheirStore = Enumerable.Range(0, Locals).All(local => liveness.IsLive((false, local), 2 * local + 2));
        var noneLiveAfterTheirRead = Enumerable.Range(0, Locals).All(local => !liveness.IsLive((false, local), 2 * Locals + 2 * local + 2));
        var noneLiveAtTheirStore = Enumerable.Range(0, Locals).All(local => !liveness.IsLive((false, local), 2 * local));

        Assert.True(allLiveAfterTheirStore);
        Assert.True(noneLiveAfterTheirRead);
        Assert.True(noneLiveAtTheirStore);
    }

    private static CilSlotLiveness Liveness(ImmutableArray<CilInstruction> body, params (bool, int)[] slots) =>
        new CilSlotLivenessAnalyzer(new SlotAccessReader()).Analyze(body, Enumerable.Range(0, body.Length).ToDictionary(static index => index), slots);

    private static ImmutableArray<CilInstruction> Body(params (CilOperation Operation, CilOperand Operand)[] code) =>
        [.. code.Select(static (instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))];
}
