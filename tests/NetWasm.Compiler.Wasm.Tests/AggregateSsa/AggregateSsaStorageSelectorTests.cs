// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaStorageSelectorTests
{
    private static readonly ImmutableDictionary<int, ControlFlow.Structured.StructuredBlockId> Blocks =
        ImmutableDictionary<int, ControlFlow.Structured.StructuredBlockId>.Empty.Add(0, default).Add(1, default).Add(2, default);

    [Theory]
    [InlineData("read and written", false, true)]
    [InlineData("read and written", true, true)]
    [InlineData("written only", false, true)]
    [InlineData("written only", true, false)]
    [InlineData("reloaded only", false, true)]
    [InlineData("reloaded only", true, false)]
    [InlineData("reloaded and read", true, true)]
    [InlineData("stored only", false, false)]
    [InlineData("untouched", false, false)]
    [InlineData("misaligned", false, false)]
    [InlineData("short", false, false)]
    [InlineData("float", false, false)]
    [InlineData("long", false, true)]
    [InlineData("reference lane", false, true)]
    [InlineData("integer lane", false, false)]
    [InlineData("called outside the blocks", false, false)]
    public void SelectsStorageWhoseLanesPayOff(string shape, bool requireRead, bool selected)
    {
        var write = Access(0, 0, writes: true);
        var read = Access(1, 0, writes: false);
        ManagedAggregateLaneAccess[] accesses = shape switch
        {
            "written only" => [write],
            "reloaded only" or "stored only" or "untouched" => [],
            "reloaded and read" => [read],
            "misaligned" => [write, read with { Address = read.Address with { ByteOffset = 2 } }],
            "short" => [write, read with { Size = 2 }],
            "float" => [write, read with { StackKind = CliValueKind.F4 }],
            "long" => [write, read with { Size = sizeof(long), StackKind = CliValueKind.I8 }],
            "reference lane" => [write with { LaneOffsets = [0], StackKind = CliValueKind.ManagedReference }],
            "integer lane" => [write with { LaneOffsets = [0] }],
            _ => [write, read],
        };
        ManagedAggregateMaterialization[] calls = shape switch
        {
            "reloaded only" or "reloaded and read" => [Call(2, reload: true)],
            "stored only" => [Call(2)],
            "called outside the blocks" => [Call(9)],
            _ => [],
        };

        var storages = new AggregateSsaStorageSelector()
            .Select(Analysis([Storage(Pair)], accesses, calls), Blocks, requireRead);

        Assert.Equal(selected ? [Pair] : [], storages.Keys);
    }
}
