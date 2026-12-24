// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class WasmOutlinedBodyWriterTests
{
    private const byte I32 = 0x7F;
    private readonly WasmOutlinedBodyWriter _writer = new();

    [Fact]
    public void ARegionBecomesItsCallAndTheWayItTook()
    {
        // Two ways, the return and the block, and one output: the way goes through local 2.
        var body = Read(Body(Locals(I32), Block, Call, Get(0), BrIf(0), Get(0), Return, End, Call, Get(1)), sites: [11, 12]);

        var outlined = _writer.Write(body, [new(Region(1, 5, drop: 1), 1, [0, 1], [1], [], true, [0])], [9]);

        Assert.Equal([0x02, 0x01, I32, 0x01, I32, .. Block, .. Get(0), .. Get(1), 0x10, 9, .. Set(2), .. Set(1),
            .. Get(2), .. Const(0), 0x46, .. BrIf(1), .. Br(0), .. End, .. Call, .. Get(1), 0x0B], outlined.Body);
        Assert.Equal([0, 12], outlined.CallSites);
    }

    [Fact]
    public void ARegionWithOneWayGoesItDirectly()
    {
        var body = Read(Body(Locals(), Get(0), Return));

        Assert.Equal(Body(Locals(), Get(0), [0x10, 9], Return),
            _writer.Write(body, [new(Region(0, 1), 0, [0], [], [], true, [])], [9]).Body);
        Assert.Empty(_writer.Write(body, [new(Region(0, 1), 0, [0], [], [], true, [])], [9]).CallSites);
    }

    [Fact]
    public void ARegionWithNoWayOutTraps() => Assert.Equal(Body(Locals(), [0x10, 9], [0x00]),
        _writer.Write(Read(Body(Locals(), Get(0), [0x1A], [0x00])), [new(Region(0, 2), 0, [], [], [0], false, [])], [9]).Body);

    [Fact]
    public void AKeptRegionLosesOnlyItsDroppedCallsAndTheirSites()
    {
        var body = Read(Body(Locals(), Call, Call, Get(0), Return), sites: [3, 4]);

        var outlined = _writer.Write(body,
            [new(Region(0, 3, drop: 1, kind: WasmOutlineRegionKind.Kept), 0, [], [], [], false, [])], [0]);

        Assert.Equal(Body(Locals(), Call, Get(0), Return), outlined.Body);
        Assert.Equal([4], outlined.CallSites);
    }

    [Fact]
    public void AFunctionAndALabelPast127TakeTwoBytes()
    {
        var body = Read(Body(Locals(), Get(0), Return));

        Assert.Equal(Body(Locals(), Get(0), [0x10, 0xAC, 0x02], Return),
            _writer.Write(body, [new(Region(0, 1), 0, [0], [], [], true, [])], [300]).Body);
    }

    // Ways past 63 need a second byte in the signed constant they are compared with, and 128 local groups a second byte
    // in the count.
    [Fact]
    public void ManyWaysAndLocalsAreWrittenInAsManyBytesAsTheyNeed()
    {
        var types = Enumerable.Repeat(I32, 128).ToArray();
        byte[] locals = [.. Leb(types.Length), .. types.SelectMany(static type => new byte[] { 1, type })];
        var blocks = Enumerable.Repeat(Block, 66).ToArray();
        var ends = Enumerable.Repeat(End, 66).ToArray();
        var body = Read(Body(locals, [.. blocks, Return, .. ends, Get(0)]));

        var outlined = _writer.Write(body, [new(Region(66, 66), 66, [], [], [], false, [.. Enumerable.Range(0, 66)])], [9]).Body;

        Assert.Equal([0x81, 0x01], outlined[..2]);
        Assert.Contains("41C00046", Convert.ToHexString(outlined), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAMissingArgument()
    {
        var body = Read(Body(Locals()));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(body, null!, []));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(body, [], null!));
    }
}
