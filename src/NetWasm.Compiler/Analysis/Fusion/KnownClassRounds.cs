// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A copy that knows the class of an argument makes an object by calling it, as Sum does the enumerator of its source, and so
// does a method that calls a collection it makes itself. The call is through an interface, so the object shows only once the
// call is the class's own.
internal sealed class KnownClassRounds(
    IMethodSpecializer directCalls,
    IInliningRounds exposing,
    IInliningRounds rounds,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IInliningRounds
{
    private readonly IMethodSpecializer _directCalls = directCalls ?? throw new ArgumentNullException(nameof(directCalls));
    private readonly IInliningRounds _exposing = exposing ?? throw new ArgumentNullException(nameof(exposing));
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var direct = _directCalls.Rewrite(method.Body);
        return _rounds.Inline(ReferenceEquals(direct, method.Body)
            ? method
            : Validated(method.Method, _exposing.Inline(Validated(method.Method, direct))));
    }

    private ManagedMethodBody Validated(MethodInstanceModel method, CilMethodBody body) =>
        new(method, _stacks.Validate(_graphs.Build(body)));
}
