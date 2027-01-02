// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedFunctionProfitabilityTests
{
    private const byte I32Const = 0x41, CallOpcode = 0x10;

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void AFewCopiesNeverPay(int copies, bool pays) =>
        Assert.Equal(pays, new WasmSharedFunctionProfitability().Pays(Shared(copies, 2000), 100));

    // Copies of a body of s bytes with one parameter, one constant of 3 bytes and one callee, in a module whose indices take a byte:
    // each copy keeps 11 bytes (no locals, its argument, the slot, the constant, the call and the end) and takes a table
    // entry, and the shared body grows by 2 bytes at each of the two places and 3 for its parameters' types. Four copies
    // save 3 * s - 4 * 12 - 7.
    [Theory]
    [InlineData(359, false)]
    [InlineData(360, true)]
    public void CopiesPayFromThatManySavedBytes(int length, bool pays) =>
        Assert.Equal(pays, new WasmSharedFunctionProfitability().Pays(Shared(4, length), 100));

    // The shared body, the slot, the call and the table entry of a larger module take more bytes: 12 more in all.
    [Theory]
    [InlineData(363, false)]
    [InlineData(364, true)]
    public void LongerIndicesCostMore(int length, bool pays) =>
        Assert.Equal(pays, new WasmSharedFunctionProfitability().Pays(Shared(4, length), 200));

    // Without a callee that differs there is no slot to hand over and no table entry.
    [Fact]
    public void CopiesThatCallTheSameFunctionsNeedNoSlot()
    {
        var shared = Shared(4, 356) with { Callees = [], Values = [new(WasmPlaceSource.Parameter, 0), new(WasmPlaceSource.Body, 0)] };

        Assert.True(new WasmSharedFunctionProfitability().Pays(shared, 100));
    }

    // More parameters than an engine takes would make the module invalid.
    [Theory]
    [InlineData(998, true)]
    [InlineData(999, false)]
    public void AFunctionNeverGetsMoreParametersThanEnginesTake(int parameters, bool pays) =>
        Assert.Equal(pays, new WasmSharedFunctionProfitability().Pays(Shared(4, 100_000) with { ParameterCount = parameters }, 100));

    [Fact]
    public void RejectsAMissingFunction() =>
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionProfitability().Pays(null!, 0));

    private static WasmSharedFunction Shared(int copies, int length) => new(
        new(0, [.. Enumerable.Range(0, copies).Select(copy => new WasmFunctionCopy(
            copy, new WasmMergeRange(0, length), [new(1, 4, I32Const, 1000 + copy), new(4, 6, CallOpcode, copy)]))]),
        1, [new(WasmPlaceSource.Parameter, 0), new(WasmPlaceSource.Table, 0)], [0], [1]);
}
