// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class WindowOperandRefuserTests
{
    private sealed class FixedKind(CliValueKind kind) : IStackKindReader
    {
        public List<int> Asked { get; } = [];

        public CliValueKind Read(CallHoistingState state, int index)
        {
            Asked.Add(index);
            return kind;
        }
    }

    private static readonly HashSet<(bool Argument, int Index)> Written = [(false, 1), (true, 0)];

    private static bool Refuses(CilInstruction instruction, CliValueKind kind = CliValueKind.F8) =>
        new WindowOperandRefuser(new FixedKind(kind)).Refuses(State([Arg(0), instruction]), 1, Written);

    [Fact]
    public void AReadOfALocalTheLoopWritesIsRefused()
    {
        Assert.True(Refuses(Local(1)));
        Assert.False(Refuses(Local(0)));
    }

    [Fact]
    public void AReadOfAnArgumentTheLoopWritesIsRefused()
    {
        Assert.True(Refuses(Arg(0)));
        Assert.False(Refuses(Arg(1)));
    }

    [Theory]
    [InlineData(CliValueKind.F4, false)]
    [InlineData(CliValueKind.F8, false)]
    [InlineData(CliValueKind.I4, true)]
    [InlineData(CliValueKind.Unknown, true)]
    public void OnlyAFloatingDivisionIsAccepted(CliValueKind kind, bool refused) =>
        Assert.Equal(refused, Refuses(I(CilOperation.Divide), kind));

    [Fact]
    public void ADivisionAsksForTheKindOfTheInstructionBeforeIt()
    {
        var kinds = new FixedKind(CliValueKind.F8);

        new WindowOperandRefuser(kinds).Refuses(State([Arg(0), I(CilOperation.Divide)]), 1, Written);

        Assert.Equal([0], kinds.Asked);
    }

    [Fact]
    public void AnyOtherInstructionIsAccepted() =>
        Assert.False(Refuses(I(CilOperation.Add)));

    [Fact]
    public void RejectsAMissingKindReader() =>
        Assert.Throws<ArgumentNullException>(() => new WindowOperandRefuser(null!));
}
