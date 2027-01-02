// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// A snapshot is taken at each store. A loop that stores an array takes one for the loops inside it that read the same of it on
// every turn; one that reads the array only itself would take one for every turn.
internal sealed class RepeatedArrayStoreFinder(IRepeatedCodeReader repeatedCode, ILoopArrayReadFinder reads) : IRepeatedArrayStoreFinder
{
    private readonly IRepeatedCodeReader _repeatedCode = repeatedCode ?? throw new ArgumentNullException(nameof(repeatedCode));
    private readonly ILoopArrayReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));

    public IReadOnlySet<ArrayReferenceSlot> Find(
        StructuredMethod method, IReadOnlyDictionary<int, ArrayReferenceSlot> accesses, IReadOnlySet<ArrayReferenceSlot> grids)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(accesses);
        ArgumentNullException.ThrowIfNull(grids);
        var slots = accesses.Values.ToHashSet();
        var found = new HashSet<ArrayReferenceSlot>();
        if (slots.Count == 0) return found;
        var code = _repeatedCode.Read(method);
        var inside = code.Select(static _ => new HashSet<ArrayReferenceSlot>()).ToArray();
        // What encloses stands first, so what is inside is complete when its turn comes.
        for (var index = code.Count - 1; index >= 0; index--)
        {
            var (enclosing, blocks) = code[index];
            var instructions = blocks.SelectMany(block => method.Blocks[block].Instructions).ToArray();
            found.UnionWith(instructions
                .Where(static at => at.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
                .Select(static at => new ArrayReferenceSlot(at.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(at)))
                .Where(slot => slots.Contains(slot) && !inside[index].Contains(slot)));
            if (enclosing < 0) continue;
            inside[enclosing].UnionWith(inside[index]);
            inside[enclosing].UnionWith(_reads.Find(instructions, accesses, grids));
        }
        return found;
    }
}
