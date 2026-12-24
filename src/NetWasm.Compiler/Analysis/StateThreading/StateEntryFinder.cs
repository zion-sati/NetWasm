// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// The start finds zeros in a method that zeroes its locals. An exception reaches a handler from any instruction it
// protects, so nothing is known of the state there; a catch and a filter start with the exception on the stack.
// Nothing enters the handler of a block no path runs.
internal sealed class StateEntryFinder : IStateEntryFinder
{
    public ImmutableArray<StateEntry> Find(StateThreadedMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.Graph.MethodBody;
        var unknown = method.Locals.Select(static _ => (int?)null).ToImmutableArray();
        return
        [
            new(method.Graph.Entry.StartOffset, body.InitializesLocals ? [.. method.Locals.Select(static _ => (int?)0)] : unknown, []),
            .. method.Graph.ReachableRegions.Select(region => new StateEntry(region.HandlerOffset, unknown,
                region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter ? [null] : [])),
            .. method.Graph.ReachableRegions.Where(static region => region.FilterOffset is not null)
                .Select(region => new StateEntry(region.FilterOffset!.Value, unknown, [null])),
        ];
    }
}
