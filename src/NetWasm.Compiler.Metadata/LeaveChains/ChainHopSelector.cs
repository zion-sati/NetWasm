// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class ChainHopSelector : IChainHopSelector
{
    public ChainHops Select(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, LeaveExit> exits, ScopePassage passage)
    {
        var added = new List<ChainStep>();
        var sources = new Dictionary<ChainStep, int>();
        var firstHops = new Dictionary<int, ChainStep>();
        foreach (var (index, exit) in exits.OrderBy(pair => pair.Key))
        {
            var exited = exit.Scopes;
            if (exited.Skip(1).Any(scope => !passage.Leads(scope, exit.Target)))
            {
                continue;
            }
            for (var step = 1; step < exited.Count; step++)
            {
                var hop = new ChainStep(exited[step], exit.Target);
                if (sources.TryAdd(hop, instructions[index].SourceOffset)) added.Add(hop);
            }
            firstHops.Add(index, new ChainStep(exited[1], exit.Target));
        }
        return new ChainHops(added, sources, firstHops);
    }
}
