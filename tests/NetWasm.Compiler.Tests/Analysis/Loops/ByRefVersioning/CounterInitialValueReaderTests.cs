// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class CounterInitialValueReaderTests
{
    // The constant stored before the jump into the loop, where nothing between branches or is reached by a branch.
    [Theory]
    [InlineData("constant", 4)]
    [InlineData("past another store", 4)]
    [InlineData("negative", null)]
    [InlineData("not a constant", null)]
    [InlineData("a branch between", null)]
    [InlineData("a target between", null)]
    [InlineData("a store a branch reaches", null)]
    [InlineData("a return between", null)]
    [InlineData("never stored", null)]
    public void ReadsTheConstantTheCounterStartsAt(string shape, int? expected)
    {
        var value = shape switch
        {
            "negative" => I(CilOperation.LoadInt32, -1),
            "not a constant" => I(CilOperation.LoadArgument, 0),
            _ => I(CilOperation.LoadInt32, 4),
        };
        var between = shape switch
        {
            "past another store" => I(CilOperation.StoreLocal, 1),
            "a branch between" => Jump(CilOperation.BranchIfTrue, 0),
            "a return between" => I(CilOperation.Return),
            _ => I(CilOperation.Nop),
        };
        var store = I(CilOperation.StoreLocal, shape == "never stored" ? 1 : 0);
        var code = Numbered(I(CilOperation.Nop), value, store, between, Jump(CilOperation.Branch, 0));
        HashSet<int> targets = shape switch
        {
            "a target between" => [3],
            "a store a branch reaches" => [2],
            _ => [],
        };

        Assert.Equal(expected, new CounterInitialValueReader().Read(code, 4, 0, targets));
    }
}
