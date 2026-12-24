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
    public List<(CilInstruction, CilInstruction)>? Find(List<Store> stores, IEnumerable<Fold> folds, IEnumerable<Element> copies)
    {
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(folds);
        ArgumentNullException.ThrowIfNull(copies);
        // Each access, the stores the body made before it, and those the vector loop makes before it.
        var accesses = stores.Select(static (store, index) => (store.Array, store.Offset, Before: index, VectorBefore: index))
            .Concat(stores.SelectMany(static (store, index) => Elements(store.Value).Select(element => Read(element, index))))
            .Concat(folds.SelectMany(static fold => Elements(fold.Value)).Concat(copies).Select(element => Read(element, stores.Count)))
            .Distinct()
            .ToArray();
        var pairs = new List<(CilInstruction, CilInstruction)>();
        for (var index = 0; index < stores.Count; index++)
        {
            var store = stores[index];
            foreach (var (array, offset, before, vectorBefore) in accesses)
            {
                // At one offset, an access the vector loop leaves on the same side of the store finds what it did.
                if (offset == store.Offset && (index < before || index >= vectorBefore)) continue;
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

    private static (CilInstruction Array, int Offset, int Before, int VectorBefore) Read(Element element, int vectorBefore) =>
        (element.Array, element.Offset, element.StoresBefore, vectorBefore);
}
