// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class OperandPairReaderTests
{
    private static readonly ImmutableArray<CilInstruction> Code =
        new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Build();

    // Operands are one instruction unless the constant reader says one starts earlier, listed as "last:first".
    [Theory]
    [InlineData("", 0, 3, 2, 3)]
    [InlineData("3:2", 0, 3, 1, 3)]
    [InlineData("2:1", 0, 3, 2, 3)]
    [InlineData("1:0,3:2", 0, 3, 1, 3)]
    [InlineData("", 2, 3, 2, 3)]
    public void PairsTheTwoOperandsEndingAtLast(string constants, int start, int last, int left, int right)
    {
        var reader = new OperandPairReader(new Constants(constants));

        Assert.Equal(new OperandPair(left, right), reader.Read(Code, start, last));
    }

    // A pair is read only when both operands lie wholly at or after start; the constant reader is never asked about
    // an index before the code.
    [Theory]
    [InlineData("", 3, 3)]
    [InlineData("", 0, -1)]
    [InlineData("", 3, 2)]
    [InlineData("2:1", 2, 3)]
    [InlineData("1:0", 0, 1)]
    [InlineData("4:3", 3, 4)]
    public void NoPairWhenAnOperandStartsBeforeStart(string constants, int start, int last)
    {
        var reader = new OperandPairReader(new Constants(constants));

        Assert.Null(reader.Read(Code, start, last));
    }

    // Starts each listed operand's constant at its first index; any other operand is no constant.
    private sealed class Constants(string starts) : IIntegerConstantReader
    {
        private readonly Dictionary<int, int> _firsts = starts.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(static pair => pair.Split(':')).ToDictionary(static pair => int.Parse(pair[0], CultureInfo.InvariantCulture), static pair => int.Parse(pair[1], CultureInfo.InvariantCulture));

        public IntegerConstant? Read(ImmutableArray<CilInstruction> instructions, int last)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(last);
            return _firsts.TryGetValue(last, out var first) ? new IntegerConstant(1, CliValueKind.I4, first) : null;
        }
    }
}
