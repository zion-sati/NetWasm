// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Contradictions;

// Decides what a contradiction that the repeated cut found no code for means (ContradictionResolvingReducer). A build that
// replays an earlier one's receivers can keep code no value leads to from the cut, so such a program is built again with its
// receivers followed anew, and the checks look at it once more. One found in a program built that way is a defect of the
// compiler, and the compile fails with what the check found.
internal sealed class SettledContradictionChecker(
    PendingContradiction pending,
    ReceiverFlowRestart restart,
    ISettledProgramChecker next) : ISettledProgramChecker
{
    private readonly PendingContradiction _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly ReceiverFlowRestart _restart = restart ?? throw new ArgumentNullException(nameof(restart));
    private readonly ISettledProgramChecker _next = next ?? throw new ArgumentNullException(nameof(next));

    public bool Check(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        if (_pending.Text is not { } contradiction) return _next.Check(program, roots);
        if (!_restart.Replays) throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, contradiction));
        _pending.Text = null;
        _restart.Requested = true;
        return false;
    }
}
