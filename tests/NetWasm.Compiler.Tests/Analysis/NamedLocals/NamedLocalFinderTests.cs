// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NamedLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests.Analysis.NamedLocals;

// A load, a store and an address name a local, as do a pin and a protected region that a local decides about.
public sealed class NamedLocalFinderTests
{
    [Fact]
    public void EachWayToNameALocalCounts()
    {
        var code = new CilBuilder()
            .Local(CilOperation.LoadLocal, 1).Local(CilOperation.StoreLocal, 3)
            .Local(CilOperation.LoadLocalAddress, 5).Op(CilOperation.Pop)
            .Local(CilOperation.LoadArgument, 0).Return()
            .Build();
        var body = Body([.. Enumerable.Repeat(IntType, 12)], code) with
        {
            PinnedLocals = [7],
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Finally, 2, 1, 3, 1, null, null),
                new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 0x02000009), null) { PassThroughLocal = 9 },
            ],
        };

        var slots = new NamedLocalFinder().Find(body);

        Assert.Equal([1, 3, 5, 7, 9], slots.First);
        Assert.Equal([-1, 0, -1, 1, -1, 2, -1, 3, -1, 4, -1, -1], slots.Index);
    }

    [Fact]
    public void AMissingBodyIsRefused() => Assert.Throws<ArgumentNullException>(() => new NamedLocalFinder().Find(null!));
}
