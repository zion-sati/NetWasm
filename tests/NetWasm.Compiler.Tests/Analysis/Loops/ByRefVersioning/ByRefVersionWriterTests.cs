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

public sealed class ByRefVersionWriterTests
{
    private static readonly CilInstruction Copied = I(CilOperation.Nop);

    [Fact]
    public void WritesTheTestsTheCopysStartTheCopyAndTheOriginalJump()
    {
        var code = Loop();
        var fallback = new Fallbacks();

        var list = Write(code, fallback, entries: []);

        // The counter starts at the constant stored just before the jump; the failed test lands on that jump.
        Assert.Equal([CilOperation.BranchIfTrue, CilOperation.LoadInt32, CilOperation.StoreLocal, CilOperation.Nop, CilOperation.Branch],
            list.Select(static instruction => instruction.Operation));
        Assert.Equal(RenumberedInstructions.Local(4), list[0].Operand);
        Assert.Equal(new CilOperand.Index(2), list[2].Operand);
        Assert.Same(code[2], list[4]);
        Assert.Equal((2, []), Assert.Single(fallback.Asked));
    }

    [Fact]
    public void LoadsTheCounterWhereAnotherWayReachesTheTestsAndRunsTheFallback()
    {
        var fallback = new Fallbacks(I(CilOperation.LoadArgument, 0), I(CilOperation.Return));

        var list = Write(Loop(), fallback, entries: [1]);

        Assert.Equal((CilOperation.LoadLocal, (CilOperand)new CilOperand.Index(0)), (list[1].Operation, list[1].Operand));
        Assert.Equal([CilOperation.LoadArgument, CilOperation.Return], list.Skip(4).Select(static instruction => instruction.Operation));
        Assert.Equal(RenumberedInstructions.Local(4), list[0].Operand);
        Assert.Equal([1], Assert.Single(fallback.Asked).Entries);
    }

    [Fact]
    public void RequiresItsWritersAndFallback()
    {
        Assert.Throws<ArgumentNullException>(() => new ByRefVersionWriter(null!, new Copies(), new Fallbacks(), new CounterInitialValueReader()));
        Assert.Throws<ArgumentNullException>(() => new ByRefVersionWriter(new Tests(), null!, new Fallbacks(), new CounterInitialValueReader()));
        Assert.Throws<ArgumentNullException>(() => new ByRefVersionWriter(new Tests(), new Copies(), null!, new CounterInitialValueReader()));
        Assert.Throws<ArgumentNullException>(() => new ByRefVersionWriter(new Tests(), new Copies(), new Fallbacks(), null!));
    }

    private static List<CilInstruction> Write(ImmutableArray<CilInstruction> code, Fallbacks fallback, List<int> entries)
    {
        var body = Body(code);
        return new ByRefVersionWriter(new Tests(), new Copies(), fallback, new CounterInitialValueReader()).Write(body,
            new(3, 15, 17, Counted(code), entries, [], []), 2, [], Indices(body), Targets(body));
    }

    private sealed class Tests : IByRefTestWriter
    {
        public void Write(List<CilInstruction> list, CilMethodBody body, ByRefCandidate candidate, CilOperand failure) =>
            list.Add(new(0, 1, CilOperation.BranchIfTrue, failure));
    }

    private sealed class Copies : IByRefLoopCopyWriter
    {
        public void Write(
            List<CilInstruction> list, CilMethodBody body, ByRefCandidate candidate, int copyCounter, HashSet<int> live,
            Dictionary<int, int> indices) => list.Add(Copied);
    }
}
