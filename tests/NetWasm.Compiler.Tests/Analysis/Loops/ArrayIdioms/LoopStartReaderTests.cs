// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class LoopStartReaderTests
{
    private readonly LoopStartReader _reader = new();

    // counter0 = 3; br test;
    private static CilInstruction[] Start() =>
        [Constant(3), Local(CilOperation.StoreLocal, 0), Target(CilOperation.Branch, 3)];

    private int? Read(CilInstruction[] instructions, int jump = 2, params int[] entered) =>
        _reader.Read(Numbered(instructions), jump, counter: 0, new LoopFacts(new Dictionary<int, int>(), entered.ToHashSet()));

    [Fact]
    public void ReadsTheCountersFirstValue() => Assert.Equal(3, Read(Start()));

    [Fact]
    public void DeclinesAJumpWithNothingAheadOfIt() => Assert.Null(Read(Start(), jump: 1));

    [Fact]
    public void DeclinesAStoreToAnotherLocal()
    {
        var instructions = Start();
        instructions[1] = Local(CilOperation.StoreLocal, 1);

        Assert.Null(Read(instructions));
    }

    [Fact]
    public void DeclinesAValueThatIsNotStored()
    {
        var instructions = Start();
        instructions[1] = At(0, CilOperation.Pop);

        Assert.Null(Read(instructions));
    }

    [Fact]
    public void DeclinesAValueThatIsNotAConstant()
    {
        var instructions = Start();
        instructions[0] = Local(CilOperation.LoadArgument, 0);

        Assert.Null(Read(instructions));
    }

    // Another path that enters after the constant was pushed, or after it was stored, may bring another value.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DeclinesACounterAnotherPathSets(int entered) => Assert.Null(Read(Start(), entered: entered));
}
