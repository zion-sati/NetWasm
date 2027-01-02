// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using static NetWasm.Compiler.Tests.EnumMetadataFixtures;

namespace NetWasm.Compiler.Tests;

// The versioned descriptor of an enum: its header, then the optional values and names arrays, each address and name
// as wide as the target's pointers, written after the data laid out so far.
public sealed class EnumRuntimeDescriptorWriterTests
{
    private static readonly EnumMemberModel[] Declared = [new("Read", 1), new("Write", 2)];

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        var state = new ManagedStaticDataBuildState();
        Assert.Throws<ArgumentNullException>(() => new EnumRuntimeDescriptorWriter(null!, new StaticDataAllocator(new(ManagedLayoutSnapshot.StaticDataStart)), WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>(() => new EnumRuntimeDescriptorWriter(state, new StaticDataAllocator(state.Space), null!));
        Assert.Throws<ArgumentNullException>(() =>
            new EnumRuntimeDescriptorWriter(state, new StaticDataAllocator(state.Space), WasmTargetLayout.Wasm32).Write(null!, 5, []));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ValuesAndNamesAreWrittenAfterTheHeaderAtTheTargetsPointerWidth(WasmTarget target)
    {
        var layout = WasmTargetLayout.For(target);
        var state = new ManagedStaticDataBuildState { Space = new(19) };
        var members = Members(100, 120);

        var address = Write(state, layout, EnumMetadataPayload.Values | EnumMetadataPayload.Names, isFlags: true, members);

        var segment = Assert.Single(state.Segments);
        var headerSize = 16 + (2 * layout.AddressSize);
        var valuesAddress = address + headerSize;
        var namesAddress = valuesAddress + 16;
        Assert.Equal(24, address);
        Assert.Equal(address, segment.Address);
        Assert.Equal(namesAddress + (2 * layout.AddressSize), state.Space.Next);
        Assert.Equal([1, 6, 7, 2], [ReadInt32(segment.Data, 0), ReadInt32(segment.Data, 4), ReadInt32(segment.Data, 8), ReadInt32(segment.Data, 12)]);
        Assert.Equal(valuesAddress, ReadAddress(segment.Data, 16, layout.AddressSize));
        Assert.Equal(namesAddress, ReadAddress(segment.Data, 16 + layout.AddressSize, layout.AddressSize));
        Assert.Equal([1UL, 2UL], [ReadUInt64(segment.Data, headerSize), ReadUInt64(segment.Data, headerSize + 8)]);
        Assert.Equal([100L, 120L], [ReadAddress(segment.Data, headerSize + 16, layout.AddressSize), ReadAddress(segment.Data, headerSize + 16 + layout.AddressSize, layout.AddressSize)]);
    }

    [Fact]
    public void ValuesOnlyLeaveTheNamesAddressZeroAndEndAfterTheValues()
    {
        var layout = WasmTargetLayout.Wasm32;
        var state = new ManagedStaticDataBuildState();

        var address = Write(state, layout, EnumMetadataPayload.Values, isFlags: false, Members(100, 120));

        var segment = Assert.Single(state.Segments);
        Assert.Equal(2 + 0, ReadInt32(segment.Data, 8));
        Assert.NotEqual(0, ReadAddress(segment.Data, 16, layout.AddressSize));
        Assert.Equal(0, ReadAddress(segment.Data, 20, layout.AddressSize));
        Assert.Equal(address + 24 + 16, state.Space.Next);
        Assert.Equal(segment.Data.Length, state.Space.Next - address);
    }

    [Fact]
    public void NamesOnlyLeaveTheValuesAddressZero()
    {
        var layout = WasmTargetLayout.Wasm32;
        var state = new ManagedStaticDataBuildState();

        var address = Write(state, layout, EnumMetadataPayload.Names, isFlags: false, Members(100, 120));

        var segment = Assert.Single(state.Segments);
        Assert.Equal(4, ReadInt32(segment.Data, 8));
        Assert.Equal(0, ReadAddress(segment.Data, 16, layout.AddressSize));
        Assert.Equal(address + 24, ReadAddress(segment.Data, 20, layout.AddressSize));
        Assert.Equal([100L, 120L], [ReadAddress(segment.Data, 24, layout.AddressSize), ReadAddress(segment.Data, 28, layout.AddressSize)]);
    }

    [Fact]
    public void NoMembersWriteOnlyTheHeaderWithNoArrays()
    {
        var layout = WasmTargetLayout.Wasm64;
        var state = new ManagedStaticDataBuildState();

        var address = Write(state, layout, EnumMetadataPayload.Values | EnumMetadataPayload.Names, isFlags: false, []);

        var segment = Assert.Single(state.Segments);
        Assert.Equal(32, segment.Data.Length);
        Assert.Equal(address + 32, state.Space.Next);
        Assert.Equal([0, 0], [ReadInt32(segment.Data, 12), (int)ReadAddress(segment.Data, 16, layout.AddressSize)]);
        Assert.Equal(0, ReadAddress(segment.Data, 24, layout.AddressSize));
    }

    [Fact]
    public void ADescriptorStartsAtTheNextEightByteBoundary()
    {
        var state = new ManagedStaticDataBuildState { Space = new(64) };

        Assert.Equal(64, Write(state, WasmTargetLayout.Wasm32, EnumMetadataPayload.Values, isFlags: false, []));
        Assert.Equal(88, state.Space.Next);
        Assert.Equal(88, Write(state, WasmTargetLayout.Wasm32, EnumMetadataPayload.Values, isFlags: false, []));
    }

    [Fact]
    public void TheUnderlyingTypeCodeIsWrittenAsGiven()
    {
        var state = new ManagedStaticDataBuildState();

        new EnumRuntimeDescriptorWriter(state, new StaticDataAllocator(state.Space), WasmTargetLayout.Wasm32)
            .Write(Pending(1, EnumMetadataPayload.Values), 8, []);

        Assert.Equal(8, ReadInt32(Assert.Single(state.Segments).Data, 4));
    }

    private static ImmutableArray<EnumMetadataMemberLayout> Members(int firstName, int secondName) =>
    [
        new("Read", 1, new(firstName, 4, 8)),
        new("Write", 2, new(secondName, 5, 8)),
    ];

    private static int Write(
        ManagedStaticDataBuildState state,
        WasmTargetLayout layout,
        EnumMetadataPayload payload,
        bool isFlags,
        ImmutableArray<EnumMetadataMemberLayout> members) =>
        new EnumRuntimeDescriptorWriter(state, new StaticDataAllocator(state.Space), layout).Write(Pending(1, payload, IntegerType, isFlags, false, Declared), 6, members);
}
