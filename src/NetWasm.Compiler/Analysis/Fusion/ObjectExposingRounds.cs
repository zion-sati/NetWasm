// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What keeps a new object from being the only one known in the method, rewritten, then the rounds again, for as long as
// that changes any: a new object no local holds, and the null tests of inlined bodies. An operator makes a different object
// for each kind of source it knows; with the tests between them gone, one is left.
internal sealed class ObjectExposingRounds(
    IInliningRounds rounds,
    IMethodSpecializer exposer,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IMethodSpecializer _exposer = exposer ?? throw new ArgumentNullException(nameof(exposer));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    // Each operator of a chain takes a few repeats before the next one's object is known, and what the last one inlines is
    // rewritten too. Few bodies change twice.
    internal const int MaximumRepeats = 16;

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.Body;
        for (var repeat = 0; repeat < MaximumRepeats; repeat++)
        {
            var exposed = _exposer.Rewrite(body);
            if (ReferenceEquals(exposed, body)) break;
            body = _rounds.Inline(new(method.Method, _stacks.Validate(_graphs.Build(exposed))));
        }
        return body;
    }
}
