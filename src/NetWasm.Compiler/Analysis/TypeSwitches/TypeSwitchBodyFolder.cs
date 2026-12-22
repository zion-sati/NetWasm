// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal sealed class TypeSwitchBodyFolder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ITypeComparisonRewriter comparisons,
    IBodyProofCarrier proofs,
    IUnreachableCodeEraser eraser) : ITypeSwitchBodyFolder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ITypeComparisonRewriter _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IBodyProofCarrier _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
    private readonly IUnreachableCodeEraser _eraser = eraser ?? throw new ArgumentNullException(nameof(eraser));

    public ManagedMethodBody Fold(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed)
    {
        ArgumentNullException.ThrowIfNull(managed);
        ArgumentNullException.ThrowIfNull(closed);
        var rewritten = _proofs.Carry(managed.Body, _comparisons.Rewrite(managed, closed));
        var erased = _eraser.Erase(rewritten, _graphs.Build(rewritten));
        return new ManagedMethodBody(managed.Method, _stacks.Validate(_graphs.Build(erased)));
    }
}
