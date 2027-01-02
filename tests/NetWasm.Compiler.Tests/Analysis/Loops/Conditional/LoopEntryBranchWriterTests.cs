// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// A branch in front of a loop that the code before it runs into, and nothing where no loop is or something else is before it.
public sealed class LoopEntryBranchWriterTests
{
    private static CilMethodBody Written(params CilInstruction[] code)
    {
        var (body, written) = new LoopEntryBranchWriter().Write(SpanLengthFixtures.Method(code));
        Assert.Equal(body.Instructions.Length - code.Length, written.Count);
        // Each goes to the instruction behind it.
        Assert.All(written, index => Assert.Equal(To(CilOperation.Branch, index + 1) with { Offset = index, NextOffset = index + 1 },
            body.Instructions[index] with { OriginalOffset = null, SequencePointOffset = null }));
        return body;
    }

    private static void LeavesAlone(CilMethodBody body)
    {
        var entered = new LoopEntryBranchWriter().Write(body);
        Assert.Same(body, entered.Body);
        Assert.Empty(entered.Written);
    }

    private static string Shown(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target } ? $"{instruction.Operation}>{target}" : $"{instruction.Operation}"));

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.Pop)]
    public void ALoopTheCodeRunsIntoIsEnteredByABranch(CilOperation before) =>
        // Both ways back go to the one branch's target.
        Assert.Equal($"{before} Branch>2 LoadArgument BranchIfTrue>2 LoadArgument BranchIfFalse>2 Return",
            Shown(Written(I(before), Arg(0), To(CilOperation.BranchIfTrue, 1), Arg(1), To(CilOperation.BranchIfFalse, 1), I(CilOperation.Return))));

    [Fact]
    public void ALoopOfOneBranchIsOne() => Assert.Equal("Nop Branch>2 Branch>2", Shown(Written(I(CilOperation.Nop), To(CilOperation.Branch, 1))));

    [Fact]
    public void EachLoopIsEnteredByABranchOfItsOwn() =>
        Assert.Equal("Nop Branch>2 LoadArgument BranchIfTrue>2 Nop Branch>6 LoadArgument BranchIfTrue>6 Return",
            Shown(Written(I(CilOperation.Nop), Arg(0), To(CilOperation.BranchIfTrue, 1), I(CilOperation.Nop), Arg(1), To(CilOperation.BranchIfTrue, 4), I(CilOperation.Return))));

    // The way on of a test that goes elsewhere runs into the loop.
    [Fact]
    public void ALoopBehindATestIsEnteredByABranch() =>
        Assert.Equal("LoadArgument BranchIfTrue>5 Branch>3 LoadArgument BranchIfTrue>3 Return",
            Shown(Written(Arg(0), To(CilOperation.BranchIfTrue, 4), Arg(1), To(CilOperation.BranchIfTrue, 2), I(CilOperation.Return))));

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Rethrow)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    public void ALoopBehindAnEndIsLeftAlone(CilOperation end)
    {
        var body = SpanLengthFixtures.Method(I(end), Arg(0), To(CilOperation.BranchIfTrue, 1), I(CilOperation.Return));

        LeavesAlone(body);
    }

    [Theory]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.Leave)]
    public void ALoopBehindABranchIsLeftAlone(CilOperation branch)
    {
        var body = SpanLengthFixtures.Method(To(branch, 3), Arg(0), To(CilOperation.BranchIfTrue, 1), I(CilOperation.Return));

        LeavesAlone(body);
    }

    [Fact]
    public void ALoopThatAProtectedBlockStartsWithIsLeftAlone()
    {
        CilInstruction[] code = [I(CilOperation.Nop), Arg(0), To(CilOperation.BranchIfTrue, 1), To(CilOperation.Leave, 5), I(CilOperation.EndFinally), I(CilOperation.Return)];

        LeavesAlone(SpanLengthFixtures.Method(code) with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 1, 3, 4, 1, null, null)] });
        // One that starts with other code has a loop like any other.
        var (body, written) = new LoopEntryBranchWriter().Write(SpanLengthFixtures.Method(code) with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 4, 4, 1, null, null)] });
        Assert.Equal([1], written);
        Assert.Equal((0, 5), (body.ExceptionRegions[0].TryOffset, body.ExceptionRegions[0].TryLength));
    }

    // Nothing runs into the first instruction, and a branch ahead makes no loop.
    [Fact]
    public void ALoopFromTheStartAndCodeWithNoLoopAreLeftAlone()
    {
        var first = SpanLengthFixtures.Method(Arg(0), To(CilOperation.BranchIfTrue, 0), I(CilOperation.Return));
        var none = SpanLengthFixtures.Method(Arg(0), To(CilOperation.BranchIfTrue, 3), I(CilOperation.Nop), I(CilOperation.Return));

        LeavesAlone(first);
        LeavesAlone(none);
    }
}
