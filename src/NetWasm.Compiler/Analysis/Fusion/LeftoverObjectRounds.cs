// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Replaces the objects no call is left to inline for. What they held is the method's own then, as after a fusion, so the same
// rounds and rules follow: a delegate that was in a field, as LINQ keeps those of two Where in a row, is one the method knows.
// After a fusion they follow where no object is left as well: the last one going can be what shows the call another path ends
// in, as the enumerator of the empty array that Where returns for one.
internal sealed class LeftoverObjectRounds(
    INonEscapingAllocationReplacer objects,
    IInliningRounds settling,
    IFusedBodyFinisher finisher,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    bool isFused) : IInliningRounds
{
    private readonly INonEscapingAllocationReplacer _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IInliningRounds _settling = settling ?? throw new ArgumentNullException(nameof(settling));
    private readonly IFusedBodyFinisher _finisher = finisher ?? throw new ArgumentNullException(nameof(finisher));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.Body;
        var replaced = _objects.Rewrite(body);
        if (!isFused && ReferenceEquals(replaced, body)) return body;
        var settled = _settling.Inline(new(method.Method, _stacks.Validate(_graphs.Build(replaced))));
        return ReferenceEquals(settled, body) ? body : _finisher.Finish(settled, broughtIn: 0, body) ?? body;
    }
}
