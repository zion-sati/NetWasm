// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The instruction that pushed the value each given store takes, where one can be named. A store right after a vector load
// takes it; any other is looked up in the body's typed entry stacks, which only a body with such a store pays to build.
internal sealed class StoredVectorProducerFinder(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks) : IStoredVectorProducerFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public IReadOnlyDictionary<int, int> Find(CilMethodBody body, IReadOnlyCollection<int> stores)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(stores);
        var instructions = body.Instructions;
        var producers = new Dictionary<int, int>();
        StackSlotProducers? slots = null;
        foreach (var store in stores.Distinct())
        {
            if (instructions[store - 1].Operation == CilOperation.LoadVector128)
            {
                producers[store] = store - 1;
                continue;
            }
            slots ??= new StackSlotProducers(body, _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks);
            if (slots.FindTop(store) is { } producer) producers[store] = producer;
        }
        return producers;
    }
}
