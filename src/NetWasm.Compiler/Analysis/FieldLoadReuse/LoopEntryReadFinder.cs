// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// The loops of a do-while, whose body comes first: only branches from further on lead back to their first instruction, and
// the instruction before it runs on into it. A read counts when the loop only pushes values ahead of it and no protected
// block starts in between, so that it finds what the same read just before the loop would, and throws where that would.
internal sealed class LoopEntryReadFinder(IMethodBranchLayoutReader layouts) : ILoopEntryReadFinder
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public IReadOnlyDictionary<int, int> Find(CilMethodBody body, IReadOnlyCollection<int> reads)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(reads);
        var found = new Dictionary<int, int>();
        if (reads.Count == 0) return found;
        var layout = _layouts.Read(body);
        foreach (var (start, sources) in layout.Sources)
        {
            if (start > 0 && sources.All(source => source >= start) && CilControl.FallsThrough(body.Instructions[start - 1].Operation) &&
                First(body, start) is var first && reads.Contains(first) && layout.Blocks[first] == layout.Blocks[start - 1])
            {
                found.Add(start, first);
            }
        }
        return found;
    }

    private static int First(CilMethodBody body, int start)
    {
        var index = start;
        while (body.Instructions[index].Operation is CilOperation.Nop or CilOperation.LoadLocal or CilOperation.LoadArgument or
            CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or
            CilOperation.LoadNull or CilOperation.Duplicate)
        {
            index++;
        }
        return index;
    }
}
