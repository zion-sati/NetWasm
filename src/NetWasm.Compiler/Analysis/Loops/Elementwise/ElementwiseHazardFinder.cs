// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal sealed class ElementwiseHazardFinder : IElementwiseHazardFinder
{
    public List<(CilInstruction, CilInstruction)>? Find(List<Store> stores)
    {
        ArgumentNullException.ThrowIfNull(stores);
        var accesses = stores.Select(static store => (store.Array, store.Offset))
            .Concat(stores.SelectMany(static store => Elements(store.Value)).Select(static element => (element.Array, element.Offset)))
            .Distinct()
            .ToArray();
        var pairs = new List<(CilInstruction, CilInstruction)>();
        foreach (var store in stores)
        {
            foreach (var (array, offset) in accesses)
            {
                if (offset == store.Offset) continue;
                if (SameArray(array, store.Array)) return null;
                if (!pairs.Any(pair => SameArray(pair.Item1, store.Array) && SameArray(pair.Item2, array) ||
                        SameArray(pair.Item2, store.Array) && SameArray(pair.Item1, array)))
                {
                    pairs.Add((store.Array, array));
                }
            }
        }
        return pairs;
    }
}
