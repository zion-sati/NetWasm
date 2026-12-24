// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms.ArrayIdiomFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ArrayIdioms;

public sealed class CounterIncrementCheckerTests
{
    private readonly CounterIncrementChecker _checker = new();

    // counter0 = counter0 + 1 at 1 to 4, then the test at 5.
    private static CilInstruction[] Increment() =>
    [
        At(0, CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Constant(1), At(0, CilOperation.Add),
        Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0),
    ];

    private bool Check(CilInstruction[] instructions, int jump = 0) =>
        _checker.Check(Numbered(instructions), jump, condition: 5, counter: 0);

    [Fact]
    public void FindsTheIncrementAheadOfTheTest() => Assert.True(Check(Increment()));

    [Fact]
    public void DeclinesAnIncrementThatDoesNotFollowTheJump() => Assert.False(Check(Increment(), jump: 1));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void DeclinesAnythingElseThere(int wrong)
    {
        var instructions = Increment();
        instructions[wrong] = At(0, CilOperation.Nop);

        Assert.False(Check(instructions));
    }

    [Fact]
    public void DeclinesAnotherLocalRead()
    {
        var instructions = Increment();
        instructions[1] = Local(CilOperation.LoadLocal, 1);

        Assert.False(Check(instructions));
    }

    [Fact]
    public void DeclinesAnotherStep()
    {
        var instructions = Increment();
        instructions[2] = Constant(2);

        Assert.False(Check(instructions));
    }

    [Fact]
    public void DeclinesAnotherLocalWritten()
    {
        var instructions = Increment();
        instructions[4] = Local(CilOperation.StoreLocal, 1);

        Assert.False(Check(instructions));
    }
}
