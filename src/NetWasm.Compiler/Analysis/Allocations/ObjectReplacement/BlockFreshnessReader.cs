// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A handler starts from what any point of its protected region holds. A filter and its handler both do: the handler runs
// after the filter, which ends without passing control on, so no block's state reaches it.
internal sealed class BlockFreshnessReader(IObjectFreshnessMerger merger) : IBlockFreshnessReader
{
    private readonly IObjectFreshnessMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public int[]? Read(CilMethodBody body, ObjectFreshnessStates states, BasicBlock block)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(block);
        var input = new Dictionary<int, int[]>();
        if (states.Blocks.TryGetValue(block.Index, out var reached)) _merger.Merge(input, block.Index, reached);
        for (var index = 0; index < body.ExceptionRegions.Length; index++)
        {
            var region = body.ExceptionRegions[index];
            if ((region.HandlerOffset == block.StartOffset || region.FilterOffset == block.StartOffset) &&
                states.Handlers.TryGetValue(index, out var handler))
            {
                _merger.Merge(input, block.Index, handler);
            }
        }
        return input.GetValueOrDefault(block.Index);
    }
}
