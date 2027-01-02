// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// A vector iteration runs each store for all its lanes, in the body's order, then the folds, and the copies are read
// after the loop. That is what the scalar iterations do unless one of a store's lanes and one of another access's, in the
// same vector, are one element: at different counters, as when they lie less than a vector apart, or at the same counter
// when the loop read the element before that store and the vector loop reads it after. Two stores keep their order at one
// counter. The values the loop does not change are locals and arguments: none of their kinds fills a vector, so no
// element range the vector loop's entry checks prove can hold one.
internal sealed class ElementwiseHazardFinder : IElementwiseHazardFinder
{
    // A body with more pairs of a store and an access stays scalar, which bounds the search and the tests ahead of the
    // vector loop.
    internal const int MaximumPairs = 4096;
    internal const int MaximumOverlapTests = 8;

    public List<ElementwiseHazard>? Find(List<Store> stores, List<Fold> folds, Dictionary<int, Element> copies)
    {
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(folds);
        ArgumentNullException.ThrowIfNull(copies);
        // Each element read, and how many stores the vector loop runs before reading it.
        var reads = stores.SelectMany(static (store, index) => Elements(store.Value).Select(element => (Element: element, StoresBefore: index)))
            .Concat(folds.SelectMany(static fold => Elements(fold.Value)).Concat(copies.Values)
                .Select(element => (Element: element, StoresBefore: stores.Count)))
            .Distinct()
            .ToArray();
        if ((long)stores.Count * (stores.Count + reads.Length) > MaximumPairs) return null;
        var hazards = new List<ElementwiseHazard>();
        var found = new HashSet<ElementwiseHazard>();
        var overlaps = 0;
        for (var index = 0; index < stores.Count; index++)
        {
            var store = stores[index];
            var stored = new ElementwiseBase(Copy(store.Array), store.Type, store.Span is not null);
            for (var other = index + 1; other < stores.Count; other++)
            {
                var second = stores[other];
                if (!Add(stored, new(Copy(second.Array), second.Type, second.Span is not null), store.Offset - second.Offset, true)) return null;
            }
            foreach (var (element, storesBefore) in reads)
            {
                // The loop read the element before this store and the vector loop reads it after.
                var passed = element.StoresBefore <= index && index < storesBefore;
                if (!Add(stored, new(Copy(element.Array), element.Type, element.Span is not null), store.Offset - element.Offset, !passed)) return null;
            }
        }
        return hazards;

        bool Add(ElementwiseBase first, ElementwiseBase second, int distance, bool mayCoincide)
        {
            if (distance == 0 && mayCoincide && (first.Load == second.Load || !first.IsSpan && !second.IsSpan)) return true;
            if (first.Load == second.Load) return false;
            if (first.IsSpan || second.IsSpan)
            {
                var overlap = new OverlapHazard(first, second, distance, mayCoincide);
                if (!found.Add(overlap)) return true;
                hazards.Add(overlap);
                return ++overlaps <= MaximumOverlapTests;
            }
            if (!found.Contains(new SameArrayHazard(second.Load, first.Load)) &&
                new SameArrayHazard(first.Load, second.Load) is var same && found.Add(same))
            {
                hazards.Add(same);
            }
            return true;
        }
    }
}
