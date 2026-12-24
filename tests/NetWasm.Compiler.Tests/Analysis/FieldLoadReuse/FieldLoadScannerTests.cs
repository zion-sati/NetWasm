// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadScannerTests
{
    private readonly Taken _taken = new();

    [Fact]
    public void ReadsTheBlockStartsTheFilterOffsetsAndTheAddresses()
    {
        var body = Body(new CilBuilder()
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadFieldAddress, On(X))
            .Op(CilOperation.LoadStaticFieldAddress, On(S)).Branch(CilOperation.Branch, "end")
            .Label("end").Return());
        var graph = Graph(body);
        var flow = new ExceptionalFlow([], [], [graph.Entry.Index]);

        var scan = new FieldLoadScanner(_taken).Scan(body, graph, flow);

        Assert.Equal([0, 4], scan.BlockStarts.Order().ToArray());
        Assert.Equal([0, 1, 2, 3], scan.FilterOffsets.Order().ToArray());
        Assert.Same(_taken.Slots, scan.ExposedSlots);
        Assert.Equal([X.Key, S.Key], scan.AddressedFields.OrderBy(key => key.MetadataToken).ToArray());
    }

    [Fact]
    public void TheAddressFinderIsRequired() => Assert.Equal("addressTaken",
        Assert.Throws<ArgumentNullException>(() => new FieldLoadScanner(null!)).ParamName);

    private sealed class Taken : IAddressTakenVariableFinder
    {
        public HashSet<(bool Argument, int Index)> Slots { get; } = [(false, 1)];

        public HashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions) => Slots;
    }
}
