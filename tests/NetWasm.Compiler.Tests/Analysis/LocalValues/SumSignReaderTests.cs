// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class SumSignReaderTests
{
    private const int Counter = 0, Next = 1;

    [Theory]
    [InlineData(CilOperation.Add, 1, 1)]
    [InlineData(CilOperation.Subtract, -1, -1)]
    [InlineData(CilOperation.AddChecked, null, 1)]
    [InlineData(CilOperation.SubtractChecked, null, -1)]
    [InlineData(CilOperation.AddCheckedUnsigned, null, null)]
    [InlineData(CilOperation.SubtractCheckedUnsigned, null, null)]
    [InlineData(CilOperation.Multiply, null, null)]
    public void ReadsTheSignOfASum(CilOperation operation, int? plain, int? withChecked)
    {
        Assert.Equal(plain, new PlainSumSignReader().Read(operation));
        Assert.Equal(withChecked, new CheckedSumSignReader(new PlainSumSignReader()).Read(operation));
    }

    [Theory]
    [InlineData(CilOperation.AddChecked, 5, 5)]
    [InlineData(CilOperation.SubtractChecked, 5, -5)]
    [InlineData(CilOperation.SubtractChecked, int.MinValue, int.MinValue)]
    public void ACheckedSumStoredReadsAsAPlainOne(CilOperation operation, int constant, int added)
    {
        var body = Ints(new IntegerCode().Load(Counter).Ld(constant).Op(operation).Store(Next));
        Assert.Equal(new(Counter, added, 0), new StoredLocalValueReader(new CheckedSumSignReader(new PlainSumSignReader()))
            .Read(Methods.Read(body), body.Instructions, body.Instructions.Length - 1));
    }
}
