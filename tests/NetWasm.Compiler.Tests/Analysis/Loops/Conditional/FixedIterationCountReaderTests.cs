// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Conditional;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

public sealed class FixedIterationCountReaderTests
{
    [Theory]
    [InlineData("0 to 3", 3L)]
    [InlineData("0 to 3 and a no-op", 3L)]
    [InlineData("5 to 3", -2L)]
    [InlineData("the lowest to the highest", 4294967295L)]
    [InlineData("0 to an argument", null)]
    [InlineData("0 to 3 less an argument", null)]
    [InlineData("an argument to 3", null)]
    [InlineData("another local starts at 0", null)]
    [InlineData("no start", null)]
    [InlineData("a start elsewhere", null)]
    public void TheCountIsKnownFromAConstantStartToAConstantEnd(string loop, long? expected)
    {
        ImmutableArray<CilInstruction> code = loop switch
        {
            "5 to 3" => [Int(5), Store(0), I(CilOperation.Branch)],
            "the lowest to the highest" => [Int(int.MinValue), Store(0), I(CilOperation.Branch)],
            "an argument to 3" => [Arg(0), Store(0), I(CilOperation.Branch)],
            "another local starts at 0" => [Int(0), Store(1), I(CilOperation.Branch)],
            "no start" => [Store(0), I(CilOperation.Branch)],
            "a start elsewhere" => [Int(0), I(CilOperation.Nop), I(CilOperation.Branch)],
            _ => [Int(0), Store(0), I(CilOperation.Branch)],
        };
        CilInstruction[] end = loop switch
        {
            "0 to 3 and a no-op" => [Int(3), I(CilOperation.Nop)],
            "the lowest to the highest" => [Int(int.MaxValue)],
            "0 to an argument" => [Arg(0)],
            "0 to 3 less an argument" => [Int(3), Arg(0), I(CilOperation.Subtract)],
            _ => [Int(3)],
        };

        Assert.Equal(expected, new FixedIterationCountReader().Read(code, code.Length - 1, new ElementwiseLoopHeader(0, [], end, [0])));
    }

    [Fact]
    public void TheHeaderIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new FixedIterationCountReader().Read([], 0, null!));
}
