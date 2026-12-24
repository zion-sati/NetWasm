// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// They are when no more objects are left of any class the calls brought one of, not counting those that go in any case.
// The bodies the fusion inlined after may bring objects of other classes. Calls that brought none only grew the code: a
// constructor can be one whose object is replaceable in the called method alone, where more is known of its arguments.
internal sealed class FactoryGainDecider(
    INonEscapingAllocationReplacer objects,
    IReplaceableObjectCounter counter) : IFactoryGainDecider
{
    private readonly INonEscapingAllocationReplacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IReplaceableObjectCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public bool Gains(CilMethodBody body, CilMethodBody inlined, CilMethodBody fused)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(inlined);
        ArgumentNullException.ThrowIfNull(fused);
        var made = _counter.Count(body);
        var before = _counter.Count(_objects.Rewrite(body));
        var after = _counter.Count(_objects.Rewrite(fused));
        var brought = _counter.Count(inlined).Where(kind => kind.Value > made.GetValueOrDefault(kind.Key)).ToArray();
        return brought.Length > 0 && brought.All(kind => after.GetValueOrDefault(kind.Key) <= before.GetValueOrDefault(kind.Key));
    }
}
