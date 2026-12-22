// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.GarbageCollection.Tests.YoungObjects.YoungObjectFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.YoungObjects;

// The finder composed of its actors reports a store of null and a store into a young this.
public sealed class YoungObjectStoreFinderFactoryTests
{
    [Fact]
    public void TheComposedFinderReportsTheStoresThatNeedNoRecord()
    {
        // 0 ldarg.0; 1 ldarg.1; 2 stfld (into a young this); 3 ldarg.1; 4 ldarg.1; 5 stfld (into another object);
        // 6 ldarg.1; 7 ldnull; 8 stfld (of null); 9 ret
        var body = Body([(CilOperation.LoadArgument, Idx(0)), (CilOperation.LoadArgument, Idx(1)), (CilOperation.StoreField, Field),
            (CilOperation.LoadArgument, Idx(1)), (CilOperation.LoadArgument, Idx(1)), (CilOperation.StoreField, Field),
            (CilOperation.LoadArgument, Idx(1)), (CilOperation.LoadNull, None), (CilOperation.StoreField, Field),
            (CilOperation.Return, None)],
            [Depth(0), Depth(1), Depth(2), Depth(0), Depth(1), Depth(2), Depth(0), Depth(1), Depth(2), Depth(0)], youngThis: true);

        var found = new YoungObjectStoreFinderFactory().Create().Find(body, Safepoints());

        Assert.Equal([2, 8], found.Order());
    }
}
