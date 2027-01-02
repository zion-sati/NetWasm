// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class RegionOriginFinderTests
{
    private readonly RegionOriginFinder _finder = new(new LocalOriginFinder());

    private static CilExceptionRegion Region(int start, int length) => new(CilExceptionRegionKind.Finally, start, length, 20, 1, null, null);

    private static Dictionary<int, ObjectStores> StoresAt(ObjectReplacementMethod method, params (int Index, ObjectStore Store)[] stores) =>
        stores.GroupBy(store => method.Blocks[store.Index]).ToDictionary(static block => block.Key,
            static block => new ObjectStores([.. block.Select(static store => store.Index)], [.. block.Select(static store => store.Store)]));

    // Eight instructions of one block, with stores of local 0's allocations 0 to 3 after the instructions 1, 2, 4 and 5.
    [Fact]
    public void EveryPointOfTheRegionIsAsked()
    {
        var code = new CilBuilder();
        for (var index = 0; index < 8; index++) code.Op(CilOperation.Nop);
        var method = Facts(Body(code.Return()));
        var stores = StoresAt(method, (1, new(0, 0, 0)), (2, new(0, 1, 0)), (4, new(0, 2, 0)), (5, new(0, 3, 0)));

        // From 2 to 5: the object brought in, and those of the stores at 2 and 4, but not at its last instruction.
        Assert.Equal([0, 1, 2], _finder.Find(method, stores, Region(2, 4), 0).Select(static origin => origin!.Value.Allocation!.Value).Order());
        // To the end of the body.
        Assert.Equal([2, 3], _finder.Find(method, stores, Region(5, 40), 0).Select(static origin => origin!.Value.Allocation!.Value).Order());
    }

    [Fact]
    public void EachReachedBlockIsAsked()
    {
        var method = Facts(Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "join")
            .New(0).Label("join").Return()));

        Assert.Equal([new(null, new(0, 1)), new(null, new(1, 1)), new(null, new(2, 1))], _finder.Find(method, StoresAt(method), Region(0, 5), 1).ToArray());
        Assert.Equal([new(null, new(1, 1))], _finder.Find(method, StoresAt(method), Region(2, 2), 1).ToArray());

        var cut = method with { EntryStacks = method.EntryStacks.Where(static pair => pair.Key != 2).ToDictionary() };
        Assert.Equal([new(null, new(0, 1)), new(null, new(2, 1))], _finder.Find(cut, StoresAt(cut), Region(0, 5), 1).ToArray());
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var method = Facts(Body(new CilBuilder().Return()));

        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, StoresAt(method), Region(0, 1), 0));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(method, null!, Region(0, 1), 0));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(method, StoresAt(method), null!, 0));
    }
}
