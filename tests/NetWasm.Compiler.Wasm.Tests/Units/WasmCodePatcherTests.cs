// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmCodePatcherTests
{
    // A module with one type, two functions of it, their bodies and a custom section after them.
    private static readonly byte[] Module =
    [
        0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00,
        0x01, 0x04, 0x01, 0x60, 0x00, 0x00,             // type: () -> ()
        0x03, 0x03, 0x02, 0x00, 0x00,                   // functions: two of type 0
        0x0A, 0x08, 0x02,                               // code: two bodies
        0x02, 0x00, 0x0B,                               //   no locals, end
        0x03, 0x00, 0x01, 0x0B,                         //   no locals, nop, end
        0x00, 0x05, 0x04, 0x6E, 0x6F, 0x74, 0x65,       // custom "note", empty
    ];

    [Fact]
    public void ReplacesOneBodyAndKeepsEverythingElse()
    {
        var patched = WasmCodePatcher.ReplaceBodies(Module, new Dictionary<int, byte[]>
        {
            [1] = [0x00, 0x01, 0x01, 0x0B],
        });

        Assert.NotNull(patched);
        var bodies = WasmCodePatcher.Bodies(patched);
        Assert.Equal([[0x00, 0x0B], [0x00, 0x01, 0x01, 0x0B]], bodies!);
        Assert.Equal(Module[..19], patched![..19]);
        Assert.Equal(Module[^7..], patched[^7..]);
        Assert.Equal(Module.Length + 1, patched.Length);
    }

    // A body of 128 bytes or more takes a two-byte length.
    [Fact]
    public void ALongBodyTakesAMultiByteLength()
    {
        byte[] body = [0x00, .. Enumerable.Repeat((byte)0x01, 200), 0x0B];

        var patched = WasmCodePatcher.ReplaceBodies(Module, new Dictionary<int, byte[]> { [0] = body });

        Assert.Equal([body, [0x00, 0x01, 0x0B]], WasmCodePatcher.Bodies(patched!)!);
    }

    [Fact]
    public void ReplacingABodyWithItselfGivesTheSameModule() =>
        Assert.Equal(Module, WasmCodePatcher.ReplaceBodies(Module, new Dictionary<int, byte[]>
        {
            [0] = [0x00, 0x0B],
        }));

    [Fact]
    public void RefusesAPositionPastTheDefinedFunctionsAndMalformedModules()
    {
        Assert.Null(WasmCodePatcher.ReplaceBodies(Module, new Dictionary<int, byte[]> { [2] = [0x00, 0x0B] }));
        Assert.Null(WasmCodePatcher.ReplaceBodies(Module.AsSpan(0, 24), new Dictionary<int, byte[]>()));
        Assert.Null(WasmCodePatcher.ReplaceBodies([1, 2, 3], new Dictionary<int, byte[]>()));
        Assert.Null(WasmCodePatcher.Bodies([1, 2, 3]));
    }

    private static readonly byte[] Header = [0x00, 0x61, 0x73, 0x6D, 0x01, 0x00, 0x00, 0x00];

    private static byte[] Section(byte id, params byte[] payload) => [id, (byte)payload.Length, .. payload];

    // Each malformed shape a module can take refuses the patch rather than guessing: an empty
    // function count, code for another number of functions, a body longer than its section,
    // trailing code bytes, an overlong LEB128, and no code at all.
    [Theory]
    [InlineData("function count")]
    [InlineData("code count")]
    [InlineData("other count")]
    [InlineData("long body")]
    [InlineData("trailing")]
    [InlineData("overlong")]
    [InlineData("no code")]
    public void RefusesEveryMalformedShapeToPatch(string damage)
    {
        byte[] functions = Section(0x03, 0x01, 0x00);
        byte[] module = damage switch
        {
            "function count" => [.. Header, .. Section(0x03)],
            "code count" => [.. Header, .. functions, .. Section(0x0A)],
            "other count" => [.. Header, .. functions, .. Section(0x0A, 0x02, 0x02, 0x00, 0x0B, 0x02, 0x00, 0x0B)],
            "long body" => [.. Header, .. functions, .. Section(0x0A, 0x01, 0x09, 0x00, 0x0B)],
            "trailing" => [.. Header, .. functions, .. Section(0x0A, 0x01, 0x02, 0x00, 0x0B, 0x00)],
            "overlong" => [.. Header, 0x01, 0x80, 0x80, 0x80, 0x80, 0x80],
            _ => [.. Header, .. functions],
        };

        Assert.Null(WasmCodePatcher.ReplaceBodies(module, new Dictionary<int, byte[]>()));
    }

    [Theory]
    [InlineData("code count")]
    [InlineData("long body")]
    [InlineData("truncated")]
    [InlineData("no code")]
    public void RefusesEveryMalformedShapeToRead(string damage)
    {
        byte[] module = damage switch
        {
            "code count" => [.. Header, .. Section(0x0A)],
            "long body" => [.. Header, .. Section(0x0A, 0x01, 0x09, 0x00, 0x0B)],
            "truncated" => [.. Header, 0x0A, 0x09, 0x01],
            _ => [.. Header, .. Section(0x03, 0x01, 0x00)],
        };

        Assert.Null(WasmCodePatcher.Bodies(module));
    }

    // A module whose data section holds the payload, after a custom section DataOffsets skips.
    private static byte[] Data(params byte[] payload) =>
        [.. Header, .. Section(0x00, 0x01, 0x61), .. Section(0x0B, payload)];

    // Where the bytes a program's memory holds at an address lie in the module: in an active segment of memory 0 whose
    // bytes cover the whole range, at the address's distance from the segment's offset. The data section's payload
    // starts at 14, so a lone segment's first byte is at 20.
    [Theory]
    [InlineData("i32", 16L, 2, 20)]
    [InlineData("i64", 17L, 3, 21)]
    [InlineData("second segment", 33L, 1, 28)]
    [InlineData("negative offset", 0L, 1, 21)]
    public void FindsTheBytesAnActiveSegmentOfMemoryZeroHolds(string segment, long address, int length, int offset)
    {
        var module = segment switch
        {
            "i32" => Data(0x01, 0x00, 0x41, 0x10, 0x0B, 0x04, 1, 2, 3, 4),
            "i64" => Data(0x01, 0x00, 0x42, 0x10, 0x0B, 0x04, 1, 2, 3, 4),
            "second segment" => Data(0x02, 0x00, 0x41, 0x10, 0x0B, 0x02, 1, 2, 0x00, 0x41, 0x20, 0x0B, 0x02, 3, 4),
            _ => Data(0x01, 0x00, 0x41, 0x7F, 0x0B, 0x04, 1, 2, 3, 4),
        };

        Assert.Equal(Enumerable.Range(offset, length), WasmCodePatcher.DataOffsets(module, address, length)!);
    }

    // The memory holds the byte that was written last, wherever the later segments start and end.
    [Theory]
    [InlineData(0x10, new[] { 29, 30, 22, 23 })]
    [InlineData(0x11, new[] { 20, 29, 30, 23 })]
    [InlineData(0x0F, new[] { 30, 21, 22, 23 })]
    [InlineData(0x13, new[] { 20, 21, 22, 29 })]
    [InlineData(0x14, new[] { 20, 21, 22, 23 })]
    public void ALaterSegmentIsWrittenOverAnEarlierOne(byte address, int[] offsets) =>
        Assert.Equal(offsets, WasmCodePatcher.DataOffsets(Data(0x02, 0x00, 0x41, 0x10, 0x0B, 0x04, 1, 2, 3, 4, 0x00, 0x41, address, 0x0B, 0x02, 5, 6), 16, 4)!);

    // Segments that meet may hold the bytes between them.
    [Fact]
    public void TwoSegmentsMayHoldThem() =>
        Assert.Equal([21, 27], WasmCodePatcher.DataOffsets(Data(0x02, 0x00, 0x41, 0x10, 0x0B, 0x02, 1, 2, 0x00, 0x41, 0x12, 0x0B, 0x02, 3, 4), 17, 2)!);

    // Bytes no active segment of memory 0 holds whole, and every malformed shape the reader can meet, find nothing
    // rather than a guess.
    [Theory]
    [InlineData("negative length")]
    [InlineData("short")]
    [InlineData("magic")]
    [InlineData("section size")]
    [InlineData("long section")]
    [InlineData("no data")]
    [InlineData("count")]
    [InlineData("flags")]
    [InlineData("unknown flags")]
    [InlineData("memory index")]
    [InlineData("other memory")]
    [InlineData("passive")]
    [InlineData("no offset")]
    [InlineData("offset opcode")]
    [InlineData("offset value")]
    [InlineData("overlong offset")]
    [InlineData("no end")]
    [InlineData("end opcode")]
    [InlineData("data length")]
    [InlineData("long data")]
    [InlineData("before")]
    [InlineData("past the end")]
    public void FindsNothingOutsideAnActiveSegmentOfMemoryZeroOrInAMalformedModule(string shape)
    {
        var length = shape == "negative length" ? -1 : 2;
        var address = shape switch
        {
            "before" => 15L,
            "past the end" => 19L,
            _ => 16L,
        };
        byte[] module = shape switch
        {
            "short" => Header[..7],
            "magic" => [0x00, 0x61, 0x73, 0x6E, 0x01, 0x00, 0x00, 0x00],
            "section size" => [.. Header, 0x0B, 0x80],
            "long section" => [.. Header, 0x0B, 0x7F],
            "no data" => [.. Header, .. Section(0x00, 0x01, 0x61)],
            "count" => Data(),
            "flags" => Data(0x01),
            "unknown flags" => Data(0x01, 0x03),
            "memory index" => Data(0x01, 0x02),
            "other memory" => Data(0x01, 0x02, 0x01, 0x41, 0x10, 0x0B, 0x04, 1, 2, 3, 4),
            "passive" => Data(0x01, 0x01, 0x04, 1, 2, 3, 4),
            "no offset" => Data(0x01, 0x00),
            "offset opcode" => Data(0x01, 0x00, 0x23, 0x00, 0x0B, 0x04, 1, 2, 3, 4),
            "offset value" => Data(0x01, 0x00, 0x41),
            "overlong offset" => Data([0x01, 0x00, 0x42, .. Enumerable.Repeat((byte)0x80, 10), 0x00]),
            "no end" => Data(0x01, 0x00, 0x41, 0x10),
            "end opcode" => Data(0x01, 0x00, 0x41, 0x10, 0x0F, 0x04, 1, 2, 3, 4),
            "data length" => Data(0x01, 0x00, 0x41, 0x10, 0x0B),
            "long data" => Data(0x01, 0x00, 0x41, 0x10, 0x0B, 0x09, 1),
            _ => Data(0x01, 0x00, 0x41, 0x10, 0x0B, 0x04, 1, 2, 3, 4),
        };

        Assert.Null(WasmCodePatcher.DataOffsets(module, address, length));
    }
}
