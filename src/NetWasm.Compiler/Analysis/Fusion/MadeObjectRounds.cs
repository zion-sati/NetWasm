// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Fuses the objects a method makes itself after the rounds. The fusions are composed for as many lines as make one, which
// each have a budget: a second loop over a query costs what the first does.
internal sealed class MadeObjectRounds(
    IInliningRounds rounds,
    IReplaceableConstructionReader constructions,
    Func<int, IInliningRounds> fusions,
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks) : IInliningRounds
{
    private readonly IInliningRounds _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly Func<int, IInliningRounds> _fusions = fusions ?? throw new ArgumentNullException(nameof(fusions));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public CilMethodBody Inline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = _rounds.Inline(method);
        var made = body.Instructions.Where(instruction => _constructions.Read(instruction) is not null)
            .Select(static instruction => instruction.LineOffset).Distinct().Count();
        return made == 0 ? body : _fusions(made).Inline(new(method.Method, _stacks.Validate(_graphs.Build(body))));
    }
}
