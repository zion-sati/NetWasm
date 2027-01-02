// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The flow over the body's blocks (NonNullValueFlow), where an object argument of a known-argument copy is not null
// either: none of the calls that reach the copy passes null.
internal sealed class NonNullBodyFlow(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    INonNullValueFlow flow) : INonNullBodyFlow
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly INonNullValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(method);
        var notNull = body.NonNullArguments.Union(Objects(method));
        // The same body finds the graph and the stacks another rule built.
        var read = ReferenceEquals(notNull, body.NonNullArguments) ? body : body with { NonNullArguments = notNull };
        // No dispatch sites: an earlier rewrite moved the calls the program's name by offset.
        return _flow.Solve(new(method, _stacks.Validate(_graphs.Build(read))), ImmutableDictionary<string, DispatchCallSiteModel>.Empty);
    }

    private static IEnumerable<int> Objects(MethodInstanceModel method) =>
        method.KnownArguments is { } known
            ? known.Arguments.Where(static argument => argument.Value.ExactType is not null).Select(static argument => argument.Index)
            : [];
}
