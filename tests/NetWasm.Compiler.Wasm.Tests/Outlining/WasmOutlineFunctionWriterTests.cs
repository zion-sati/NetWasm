// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Outlining;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class WasmOutlineFunctionWriterTests
{
    private const byte I32 = 0x7F;
    private const byte I64 = 0x7E;
    private const byte F64 = 0x7C;
    private readonly WasmOutlineFunctionWriter _writer = new(new Types());

    // The region: x + 1 into local 1, a branch out when it is zero, and the body's return.
    [Fact]
    public void AWayOutReturnsItsValuesTheOutputsAndItsNumber()
    {
        var body = Read(Body(Locals(I32), Block, Call, Get(0), Tee(1), BrIf(0), Get(0), Return, End, Get(1)), sites: [11]);

        var function = Write(body, new(Region(1, 6, drop: 1), 1, [0, 1], [1], [], true, [0]));

        Assert.Equal(Body(Locals(), Get(0), Tee(1), If, Const(0), Get(1), Const(1), Return, End, Get(0), Get(1), Const(0), Return),
            function.Body);
        Assert.True(function.IsNoInlining);
        Assert.Empty(function.CallSites);
        Assert.Equal("region.outlined.0", function.Name);
        Assert.Same(Types.Planned, function.Type);
    }

    [Fact]
    public void LocalsAreDeclaredByRunsAndNumberedAfterTheInputs()
    {
        var body = Read(Body(Locals(I64, I64, F64), Get(1), Set(2), Get(3), [0x1A], Get(0), Return), sites: []);

        var function = Write(body, new(Region(0, 5), 0, [0], [], [1, 2, 3], true, []));

        Assert.Equal([0x02, 0x02, I64, 0x01, F64, .. Get(1), .. Set(2), .. Get(3), 0x1A, .. Get(0), 0x0F, 0x0B], function.Body);
    }

    [Fact]
    public void ABranchInsideTheRegionStaysAndItsCallsKeepTheirSites()
    {
        var body = Read(Body(Locals(), Call, Block, Call, Br(0), End, Call, Get(0), Return), sites: [5, 6, 7]);

        var function = Write(body, new(Region(1, 7), 0, [0], [], [], true, []));

        Assert.Equal(Body(Locals(), Block, Call, Br(0), End, Call, Get(0), Return), function.Body);
        Assert.Equal([6, 7], function.CallSites);
    }

    [Fact]
    public void ABranchToTheBodysOwnBlockIsItsReturn()
    {
        var body = Read(Body(Locals(), Get(0), Br(0)));

        Assert.Equal(Body(Locals(), Get(0), Return), Write(body, new(Region(0, 1), 0, [0], [], [], true, [])).Body);
    }

    [Theory]
    [InlineData(CliValueKind.I4, new byte[] { 0x41, 0 })]
    [InlineData(CliValueKind.I8, new byte[] { 0x42, 0 })]
    [InlineData(CliValueKind.F4, new byte[] { 0x43, 0, 0, 0, 0 })]
    [InlineData(CliValueKind.F8, new byte[] { 0x44, 0, 0, 0, 0, 0, 0, 0, 0 })]
    [InlineData(CliValueKind.V128, new byte[] { 0xFD, 0x0C, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })]
    public void FallingOutPutsZerosInPlaceOfTheBodysResults(CliValueKind result, byte[] zero)
    {
        var type = WasmFunctionType.Create(result, CliValueKind.I4);
        var body = Read(Body(Locals(), Block, Get(0), [0x1A], End, [0x00]), type);

        var function = _writer.Write(body, type, new(Region(1, 2), 1, [0], [], [], true, [0]) { FallsThrough = true }, "f");

        Assert.Equal(Body(Locals(), Get(0), [0x1A], zero, Const(1), Return), function.Body);
    }

    [Fact]
    public void FallingOutWithNoReturnOrIntoTheBodysEndNeedsNoZeros()
    {
        var body = Read(Body(Locals(), Block, Get(0), [0x1A], End, Get(0)));

        Assert.Equal(Body(Locals(), Get(0), [0x1A], Return),
            Write(body, new(Region(1, 2), 1, [0], [], [], false, [0]) { FallsThrough = true }).Body);
        Assert.Equal(Body(Locals(), Get(0), Return),
            Write(body, new(Region(4, 4), 0, [0], [], [], true, []) { FallsThrough = true }).Body);
    }

    [Fact]
    public void RejectsAMissingCollaboratorAndAMissingArgument()
    {
        var body = Read(Body(Locals()));
        var plan = new WasmOutlinePlan(Region(0, 0), 0, [], [], [], false, []);
        Assert.Throws<ArgumentNullException>(() => new WasmOutlineFunctionWriter(null!));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, Unary, plan, "f"));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(body, null!, plan, "f"));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(body, Unary, null!, "f"));
    }

    private WasmFunctionDefinition Write(WasmBody body, WasmOutlinePlan plan) =>
        _writer.Write(body, Unary, plan, "region.outlined.0");

    private sealed class Types : IWasmOutlineFunctionTypePlanner
    {
        public static WasmFunctionType Planned { get; } = WasmFunctionType.Create(CliValueKind.Void);

        public WasmFunctionType Plan(WasmBody body, WasmFunctionType parent, WasmOutlinePlan plan) => Planned;
    }
}
