// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class StaticRootTableBuilderTests
{
    [Fact]
    public void TheTableIsTheCountAndTheAddressesInAscendingOrderAtTheNextWord()
    {
        var state = new ManagedStaticDataBuildState { Cursor = 101 };
        state.StaticRoots.AddRange(64, 16, 32);

        Build(state);

        var segment = Assert.Single(state.Segments);
        Assert.Equal(104, segment.Address);
        Assert.Equal(104, state.StaticRootTableAddress);
        Assert.Equal(120, state.Cursor);
        Assert.Equal([3, 16, 32, 64], Words(segment));
        Assert.Equal([16, 32, 64], state.StaticRootAddresses);
    }

    [Fact]
    public void AProgramWithoutRootsHasNoTable()
    {
        var state = new ManagedStaticDataBuildState { Cursor = 101 };

        Build(state);

        Assert.Empty(state.Segments);
        Assert.Equal(0, state.StaticRootTableAddress);
        Assert.Equal(101, state.Cursor);
    }

    [Fact]
    public void ARootAddedTwiceIsRefusedByItsAddress()
    {
        var state = new ManagedStaticDataBuildState { Cursor = 100 };
        state.StaticRoots.AddRange(32, 16, 32);

        var error = Assert.Throws<CompilerException>(() => Build(state));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Contains("static root 32 was added twice", error.Message, StringComparison.Ordinal);
        Assert.Empty(state.Segments);
    }

    [Fact]
    public void TheStateIsRequired() =>
        Assert.Equal("state", Assert.Throws<ArgumentNullException>(() => new StaticRootTableBuilder(null!)).ParamName);

    private static void Build(ManagedStaticDataBuildState state) =>
        ((IStaticRootTableBuilder)new StaticRootTableBuilder(state)).Build();

    private static int[] Words(DataSegment segment) =>
    [
        .. Enumerable.Range(0, segment.Data.Length / sizeof(int)).Select(index =>
            BinaryPrimitives.ReadInt32LittleEndian(segment.Data.AsSpan()[(index * sizeof(int))..])),
    ];
}
