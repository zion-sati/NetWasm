// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedFunctionPlannerTests
{
    private const byte I32Const = 0x41, I64Const = 0x42, CallOpcode = 0x10;

    [Fact]
    public void ValuesThatDifferAreHandedOverAndTheOthersStay()
    {
        var copies = Copies([I32Const, I32Const, CallOpcode, CallOpcode], [7, 1, 4, 9], [7, 2, 5, 9]);

        var shared = new WasmSharedFunctionPlanner().Plan(copies, 3);

        Assert.Same(copies, shared.Copied);
        Assert.Equal(3, shared.ParameterCount);
        Assert.Equal(
            [new(WasmPlaceSource.Body, 0), new(WasmPlaceSource.Parameter, 0), new(WasmPlaceSource.Table, 0), new(WasmPlaceSource.Body, 0)],
            shared.Values);
        Assert.Equal([1], shared.Constants);
        Assert.Equal([2], shared.Callees);
        Assert.Equal(2, shared.AddedParameterCount);
    }

    // The same values under another opcode are a value of another type.
    [Fact]
    public void PlacesThatAgreeInEveryCopyShareAParameterOrASlot()
    {
        var copies = Copies(
            [I32Const, I32Const, I32Const, I64Const, CallOpcode, CallOpcode, CallOpcode], [1, 1, 1, 1, 4, 4, 5], [2, 2, 3, 2, 6, 6, 5 + 2]);

        var shared = new WasmSharedFunctionPlanner().Plan(copies, 0);

        Assert.Equal(
        [
            new(WasmPlaceSource.Parameter, 0), new(WasmPlaceSource.Parameter, 0), new(WasmPlaceSource.Parameter, 1),
            new(WasmPlaceSource.Parameter, 2), new(WasmPlaceSource.Table, 0), new(WasmPlaceSource.Table, 0), new(WasmPlaceSource.Table, 1),
        ], shared.Values);
        Assert.Equal([0, 2, 3], shared.Constants);
        Assert.Equal([4, 6], shared.Callees);
        Assert.Equal(4, shared.AddedParameterCount);
    }

    [Fact]
    public void CopiesWithTheSameValuesHandNothingOver()
    {
        var shared = new WasmSharedFunctionPlanner().Plan(Copies([I32Const, CallOpcode], [1, 4], [1, 4]), 1);

        Assert.All(shared.Values, value => Assert.Equal(WasmPlaceSource.Body, value.Source));
        Assert.Equal(0, shared.AddedParameterCount);
    }

    [Fact]
    public void RejectsMissingFunctions() =>
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionPlanner().Plan(null!, 0));
}
