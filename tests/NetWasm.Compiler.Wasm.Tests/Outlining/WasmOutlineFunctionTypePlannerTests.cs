// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Outlining;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class WasmOutlineFunctionTypePlannerTests
{
    private const byte I64 = 0x7E;
    private const byte F64 = 0x7C;
    private readonly WasmOutlineFunctionTypePlanner _planner = new();

    [Fact]
    public void ReturnsTheBodysResultsThenTheOutputsThenTheWay()
    {
        var body = Read(Body(Locals(I64, F64), Block, End, Get(0)));

        var type = _planner.Plan(body, Unary, new(Region(0, 1), 1, [0, 1], [1], [2], true, [0]));

        Assert.Equal([CliValueKind.I4, CliValueKind.I8], type.Parameters);
        Assert.Equal([CliValueKind.I4, CliValueKind.I8, CliValueKind.I4], type.Results);
    }

    [Fact]
    public void ReturnsNothingForOneWayOutWithNoOutputs()
    {
        var type = _planner.Plan(Read(Body(Locals(), Block, End, Get(0))), Unary, new(Region(0, 1), 1, [], [], [], false, [0]));

        Assert.Equal(CliValueKind.Void, type.Result);
        Assert.Empty(type.Parameters);
    }

    [Theory]
    [InlineData(0x7F, CliValueKind.I4)]
    [InlineData(0x7E, CliValueKind.I8)]
    [InlineData(0x7D, CliValueKind.F4)]
    [InlineData(0x7C, CliValueKind.F8)]
    [InlineData(0x7B, CliValueKind.V128)]
    [InlineData(0x6F, null)]
    public void ANumberOrVectorPassesAsItsKind(byte type, CliValueKind? kind) =>
        Assert.Equal(kind, WasmOutlineLocalKinds.Of((WasmValueType)type));
}
