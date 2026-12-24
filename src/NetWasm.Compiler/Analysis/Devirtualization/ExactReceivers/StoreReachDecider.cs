// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// The store runs before the load on every path that reaches the load. The
// dominance tree follows normal flow only; a handler is entered only from
// its protected region, which is entered at its start, so a load in a
// handler is dominated by a store outside the region that dominates the
// region's start, as foreach's finally is by the enumerator's store.
internal sealed class StoreReachDecider : IStoreReachDecider
{
    public bool Reaches(
        CilMethodBody body,
        IReadOnlyDictionary<int, int> blocks,
        DominatorTree dominators,
        int store,
        int load)
    {
        var stored = body.Instructions[store].Offset;
        var storeBlock = blocks[stored];
        var loaded = body.Instructions[load].Offset;
        while (true)
        {
            var loadBlock = blocks[loaded];
            if (storeBlock == loadBlock
                    ? stored < loaded
                    : dominators[loadBlock].Contains(storeBlock))
            {
                return true;
            }
            if (body.ExceptionRegions
                    .Where(region => (region.FilterOffset ?? region.HandlerOffset) <= loaded &&
                        loaded < region.HandlerOffset + region.HandlerLength)
                    .MinBy(region => region.HandlerOffset + region.HandlerLength - (region.FilterOffset ?? region.HandlerOffset)) is not
                    { } handler ||
                handler.TryOffset <= stored && stored < handler.TryOffset + handler.TryLength)
            {
                return false;
            }
            loaded = handler.TryOffset;
        }
    }
}
