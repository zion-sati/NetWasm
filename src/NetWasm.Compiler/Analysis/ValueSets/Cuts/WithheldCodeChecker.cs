// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// Checks that no value of the program leads to a stop that replaced code. A build that replays the receivers an earlier one
// admitted gives a call of a method rewritten since every receiver of the method's calls of that declaration, so a call that
// no object reaches can look as if one did. A stop reached in such a program is looked for again in one whose receivers were
// followed anew, and only one reached there too fails the compile. This ends: receivers are replayed again only once a
// reduction has changed that program.
internal sealed class WithheldCodeChecker(
    IReachedStopFinder stops,
    ReceiverFlowRestart restart,
    IAnalysisStepRecorder steps) : ISettledProgramChecker
{
    private readonly IReachedStopFinder _stops = stops ?? throw new ArgumentNullException(nameof(stops));
    private readonly ReceiverFlowRestart _restart = restart ?? throw new ArgumentNullException(nameof(restart));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public bool Check(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        if (_steps.Record("left out code check", () => _stops.Find(program, roots)) is not { } reached) return true;
        if (!_restart.Replays)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
                $"The compiler left out code of {reached.Method.CanonicalName} at {reached.Stop.Offset:x4} that the program " +
                "may reach. This is a defect of the compiler: please report it with this message. Set " +
                "NetWasmManagedUntakenBranchElimination to Disabled to build the program meanwhile."));
        }
        _restart.Requested = true;
        return false;
    }
}
