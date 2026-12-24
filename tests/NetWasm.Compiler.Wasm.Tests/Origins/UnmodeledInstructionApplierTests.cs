// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Origins;

public sealed class UnmodeledInstructionApplierTests
{
    // One instruction with an entry depth, and the next one with its own.
    private static (string Stack, int[] Escaped) Apply(int produced, int? outgoing, params int[][] stack)
    {
        var next = outgoing is { } depth ? new[] { (I(1, CilOperation.Nop), depth) } : [];
        var method = Method([Aggregate], [[(I(0, CilOperation.Add), stack.Length), .. next]]);
        var origins = Addresses(stack);
        var escaped = new HashSet<int>();

        new UnmodeledInstructionApplier(new Producing(produced))
            .Apply(method, method.Blocks[method.EntryBlock].Instructions, 0, origins, escaped.UnionWith);

        return (Show(origins), [.. escaped.Order()]);
    }

    [Fact]
    public void WhatTheInstructionConsumesEscapes()
    {
        var result = Apply(1, 2, [0], [1], [2]);

        Assert.Equal("{0},{}", result.Stack);
        Assert.Equal([1, 2], result.Escaped);
    }

    [Fact]
    public void WithoutAddressesTheStackTakesTheNextDepth()
    {
        Assert.Equal(("{},{},{}", []), Apply(0, 3, []));
        Assert.Equal(("", []), Apply(0, null, []));
    }

    [Fact]
    public void AtTheEndOfABlockEveryAddressEscapes()
    {
        var result = Apply(1, null, [0], [1]);

        Assert.Equal("", result.Stack);
        Assert.Equal([0, 1], result.Escaped);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(5, 0)]
    public void ADepthTheInstructionCannotExplainEscapesEverything(int produced, int outgoing)
    {
        var result = Apply(produced, outgoing, [0], [1]);

        Assert.Equal(string.Join(",", Enumerable.Repeat("{}", outgoing)), result.Stack);
        Assert.Equal([0, 1], result.Escaped);
    }

    [Fact]
    public void RejectsAMissingCounter() => Assert.Throws<ArgumentNullException>(() => new UnmodeledInstructionApplier(null!));

    private sealed class Producing(int count) : IProducedValueCounter
    {
        public int Count(CilInstruction instruction) => count;
    }
}
