// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>Places the inputs' function definitions in the merged module.</summary>
internal static class WasmMergeFunctionOrder
{
    // Every input's function definitions in input order, the functions it hints never to inline
    // after all the others. Binaryen merges identical functions before it inlines and keeps the
    // first of them, hints and all: one empty [NoInlining] method ahead of the empty constructors
    // and Dispose methods it duplicated made every call to them a call that could not inline
    // (1,565 calls to nothing in the micro-benchmark runner). Behind them, a group of identical
    // functions keeps an ordinary one whenever it has one, and the never-inline method inlines
    // as the function it duplicates does; a function with code of its own keeps its hint.
    public static (int[][] Slots, (int, int)[] Order) Place(WasmMergeModule[] modules, int imported)
    {
        var slots = modules.Select(module => new int[module.Defined(WasmMergeModule.FunctionKind)]).ToArray();
        var order = new List<(int, int)>(slots.Sum(module => module.Length));
        var neverInlined = modules.Select(NeverInlined).ToArray();
        foreach (var last in new[] { false, true })
        {
            for (var module = 0; module < modules.Length; module++)
            {
                for (var function = 0; function < slots[module].Length; function++)
                {
                    if (neverInlined[module].Contains(function) != last) continue;
                    slots[module][function] = imported + order.Count;
                    order.Add((module, function));
                }
            }
        }
        return (slots, [.. order]);
    }

    // The definitions a kept function-level hint marks never to inline (hint value 0).
    private static HashSet<int> NeverInlined(WasmMergeModule module)
    {
        var imported = module.ImportsOfKind[WasmMergeModule.FunctionKind].Count;
        return [.. module.InlineHints
            .Where(entry => entry.Function >= imported && entry.Hint.Length == 1 && module.Bytes[entry.Hint.Start] == 0)
            .Select(entry => (int)entry.Function - imported)];
    }
}
