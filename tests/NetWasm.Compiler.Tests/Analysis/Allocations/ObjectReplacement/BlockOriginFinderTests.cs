// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class BlockOriginFinderTests
{
    private static readonly Dictionary<int, ObjectStores> None = [];
    private readonly Regions _regions = new();
    private readonly BlockOriginFinder _finder;

    public BlockOriginFinderTests() => _finder = new(new LocalOriginFinder(), _regions);

    private static ObjectReplacementMethod Diamond(bool reached = true)
    {
        var method = Facts(Body(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "join")
            .New(0).Label("join").Return()));
        return reached ? method : method with { EntryStacks = method.EntryStacks.Where(static pair => pair.Key < 2).ToDictionary() };
    }

    [Fact]
    public void TheMethodStartsWithNoObject() => Assert.Equal([null], _finder.Find(Diamond(), None, new(0, 1)).ToArray());

    [Fact]
    public void EachBlockBeforeBringsItsOwn()
    {
        var stores = new Dictionary<int, ObjectStores> { [1] = new([3], [new(0, 4, 0)]) };

        Assert.Equal([new LocalOrigin(4, default), new LocalOrigin(null, new(0, 0))],
            _finder.Find(Diamond(), stores, new(2, 0)).OrderBy(static origin => origin!.Value.Allocation is null));
        Assert.Equal([new LocalOrigin(null, new(0, 0))], _finder.Find(Diamond(reached: false), stores, new(2, 0)).ToArray());
    }

    // A filter and its handler start from the region, and each region that shares a handler brings its own.
    [Fact]
    public void AHandlerStartsFromItsRegions()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 1, 2, 1, null, 1);
        var method = Facts(Body(new CilBuilder().Branch(CilOperation.Leave, "end").Op(CilOperation.EndFilter)
            .Branch(CilOperation.Leave, "end").Label("end").Return(), region));

        Assert.Equal([_regions.Found], _finder.Find(method, None, new(method.Blocks[1], 5)).ToArray());
        Assert.Equal((region, 5), _regions.Asked);
        Assert.Contains(_regions.Found, _finder.Find(method, None, new(method.Blocks[2], 6)));
        Assert.Equal((region, 6), _regions.Asked);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, None, default));
        Assert.Throws<ArgumentNullException>(() => _finder.Find(Diamond(), null!, default));
    }

    private sealed class Regions : IRegionOriginFinder
    {
        internal LocalOrigin? Found { get; } = new(9, default);
        internal (CilExceptionRegion, int) Asked { get; private set; }

        public ImmutableArray<LocalOrigin?> Find(
            ObjectReplacementMethod method, IReadOnlyDictionary<int, ObjectStores> stores, CilExceptionRegion region, int local)
        {
            Asked = (region, local);
            return [Found];
        }
    }
}
