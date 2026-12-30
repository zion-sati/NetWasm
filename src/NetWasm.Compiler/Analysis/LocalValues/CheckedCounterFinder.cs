// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Of the locals read as others, only those a checked sum with a constant is stored to: the count a query's index keeps beside the
// counter of the loop over its source. Any other local stays the one the loop rules know, as the length of the span they
// read is.
internal sealed class CheckedCounterFinder(IDerivedLocalFinder derived) : IDerivedLocalFinder
{
    private readonly IDerivedLocalFinder _derived = derived ?? throw new ArgumentNullException(nameof(derived));

    public IReadOnlyDictionary<int, DerivedLoad> Find(LocalMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var code = method.Body.Instructions;
        var counters = code.Zip(code.Skip(1), code.Skip(2))
            .Where(static sum => sum.First.Operation == CilOperation.LoadInt32 &&
                sum.Second.Operation is CilOperation.AddChecked or CilOperation.SubtractChecked && sum.Third.Operation == CilOperation.StoreLocal)
            .Select(static sum => sum.Third.Operand).ToHashSet();
        if (counters.Count == 0) return new Dictionary<int, DerivedLoad>();
        var loads = code.Where(load => load.Operation == CilOperation.LoadLocal && counters.Contains(load.Operand))
            .Select(static load => load.Offset).ToHashSet();
        return _derived.Find(method).Where(load => loads.Contains(load.Key)).ToDictionary();
    }
}
