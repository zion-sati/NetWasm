// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class ByRefMethodFactsReaderTests
{
    private readonly Answers _answers = new();

    // The last block is not planned.
    [Fact]
    public void ThePlannedBlocksStoresAndTakenAddressesAreRead()
    {
        var flow = Flow([Op(CilOperation.LoadLocalAddress, 0), Op(CilOperation.StoreLocal, 1), Op(CilOperation.LoadArgumentAddress, 0),
            Op(CilOperation.StoreArgument, 1), Op(CilOperation.LoadArgument, 1), Op(CilOperation.StoreLocal, 1), Constant(1), Op(CilOperation.Pop),
            Op(CilOperation.Return), Op(CilOperation.LoadLocalAddress, 2), Op(CilOperation.StoreLocal, 1), Op(CilOperation.Return)]);

        var facts = new ByRefMethodFactsReader(_answers, _answers).Read(flow, [flow.Graph.Blocks[0]]);

        Assert.Equal([Local(0), Argument(0)], facts.Exposed.Order());
        Assert.Equal(new Dictionary<Slot, int> { [Local(1)] = 2, [Argument(1)] = 1 }, facts.Stores);
        Assert.Same(_answers.Offsets, facts.Offsets);
        Assert.Same(_answers.Bounds, facts.Bounds);
        Assert.Same(flow.Graph.MethodBody.NonNullArguments, facts.NonNullArguments);
    }

    [Fact]
    public void AFlowAndItsPlannedBlocksAreRequired()
    {
        var reader = new ByRefMethodFactsReader(_answers, _answers);

        Assert.Throws<ArgumentNullException>("controlFlow", () => reader.Read(null!, []));
        Assert.Throws<ArgumentNullException>("planned", () => reader.Read(Flow([Op(CilOperation.Return)]), null!));
    }

    private sealed class Answers : IAddressOffsetRangeFinder, IElementAddressBoundsFinder
    {
        public IReadOnlyDictionary<int, Int128> Offsets { get; } = new Dictionary<int, Int128>();

        public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> Bounds { get; } = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();

        public IReadOnlyDictionary<int, Int128> Find(ValidatedControlFlowGraph controlFlow) => Offsets;

        IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> IElementAddressBoundsFinder.Find(ValidatedControlFlowGraph controlFlow) => Bounds;
    }
}
