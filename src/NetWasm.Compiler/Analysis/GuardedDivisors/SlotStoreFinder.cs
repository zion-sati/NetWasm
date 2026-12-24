// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal sealed class SlotStoreFinder(ISlotAccessReader slots, IHandlerBlockFinder handlers) : ISlotStoreFinder
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IHandlerBlockFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public Dictionary<Slot, List<int>?> Find(ControlFlowGraph graph, IReadOnlyDictionary<int, int> enter)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(enter);
        var handlers = _handlers.Find(graph);
        var stores = new Dictionary<Slot, List<int>?>();
        foreach (var (block, place) in enter)
        {
            foreach (var instruction in graph.Blocks[block].Instructions)
            {
                if (_slots.Read(instruction) is not { } access) continue;
                switch (access.Kind)
                {
                    case SlotAccessKind.Address:
                        stores[access.Slot] = null;
                        break;
                    case SlotAccessKind.Store:
                        if (handlers.Contains(block))
                        {
                            stores[access.Slot] = null;
                            break;
                        }
                        if (!stores.TryGetValue(access.Slot, out var places)) stores[access.Slot] = places = [];
                        places?.Add(place);
                        break;
                }
            }
        }
        foreach (var places in stores.Values) places?.Sort();
        return stores;
    }
}
