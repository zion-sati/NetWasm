// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// A body the analysis did not take from a reduction, or one a reduction asked to be optimized again, goes through the managed
// optimizer; any other rewritten body only has its proofs found again, as it was optimized before its rewrite. What only
// unreachable code names is not reached (UnreachableCodeEraser). Each body that differs is validated again.
internal sealed class ReachableBodyOptimizer(
    IManagedBodyValidator bodies,
    IManagedMethodOptimizer optimizer,
    IMethodBodyProver proofs,
    IUnreachableCodeEraser eraser) : IReachableBodyOptimizer
{
    private readonly IManagedBodyValidator _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IManagedMethodOptimizer _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));
    private readonly IMethodBodyProver _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
    private readonly IUnreachableCodeEraser _eraser = eraser ?? throw new ArgumentNullException(nameof(eraser));

    public OptimizedBody Optimize(ReachableMethodRequest request, StartingBody starting)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(starting);
        var original = _bodies.Validate(request.Method, starting.Body);
        var optimized = request.RewrittenBody is null || starting.OptimizedAgain
            ? _optimizer.Optimize(original)
            : _proofs.Prove(starting.Body);
        var current = ReferenceEquals(optimized, starting.Body) ? original : _bodies.Validate(request.Method, optimized);
        var reachable = _eraser.Erase(current.Body, current.ControlFlow.Graph);
        var final = ReferenceEquals(reachable, current.Body) ? current : _bodies.Validate(request.Method, reachable);
        return new(original, final, ReferenceEquals(original.Body, current.Body));
    }
}
