// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Contradictions;

// Decides what a contradiction that the repeated cut found no code for means (ContradictionResolvingReducer). A build that
// replays an earlier one's receivers can keep code no value leads to from the cut, so such a program is built again with its
// receivers followed anew, and the checks look at it once more. One found in a program built that way ends the analysis with
// what the check found.
internal sealed class SettledContradictionChecker(
    PendingContradiction pending,
    ReceiverFlowRestart restart,
    ContradictedFolds folds,
    ISettledProgramChecker next) : ISettledProgramChecker
{
    private readonly PendingContradiction _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly ReceiverFlowRestart _restart = restart ?? throw new ArgumentNullException(nameof(restart));
    private readonly ContradictedFolds _folds = folds ?? throw new ArgumentNullException(nameof(folds));
    private readonly ISettledProgramChecker _next = next ?? throw new ArgumentNullException(nameof(next));

    public bool Check(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        if (_pending.Text is not { } contradiction) return _next.Check(program, roots);
        if (!_restart.Replays)
        {
            throw new UnsettledProgramException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, contradiction),
                [.. _folds.Types.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal)]);
        }
        _pending.Text = null;
        _restart.Requested = true;
        return false;
    }
}
