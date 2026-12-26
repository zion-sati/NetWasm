// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Contradictions;

// What a reduction finds true of the whole program stays true of what the program does, but a later round's program can hold
// code that says otherwise: code no value leads to was cut (ValueSets.Cuts.WithheldCodeReducer), and a method the inliner or a
// known-argument copy takes later comes as it was read, with what was cut from it. That code still never runs. The checks that
// find it, in a closure build or in a reduction, record it, and only here is it decided that code that was cut is back: the cut
// runs again. Its changes are the round's: what the reductions made of a program that holds such code waits for the next round.
// A cut that finds nothing means the program does contradict the fact, which is a defect of the compiler, so the compile fails
// with what the check found.
//
// This ends. A cut takes code out of the program that is there, and leaves none of it (UncutArmFinder), so the same program is
// never cut twice. Only another copy brings such code again, and the copies are finite: one inlined takes a call's place, and
// how deep and how large a method may grow by them is bounded (ManagedInliningBudget, InlineChainCopyCounter).
internal sealed class ContradictionResolvingReducer(
    IReachableProgramReducer inner,
    PendingContradiction pending,
    IReachableProgramReducer cut) : IReachableProgramReducer
{
    private readonly IReachableProgramReducer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly PendingContradiction _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly IReachableProgramReducer _cut = cut ?? throw new ArgumentNullException(nameof(cut));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        // What the build that made the program found comes before any reduction reads it.
        if (_pending.Text is null)
        {
            var changes = _inner.Reduce(program, roots);
            if (_pending.Text is null) return changes;
        }
        var contradiction = _pending.Text;
        _pending.Text = null;
        var without = _cut.Reduce(program, roots);
        return without.IsEmpty
            ? throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, contradiction))
            : without;
    }
}
