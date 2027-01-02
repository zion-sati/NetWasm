// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline;

// A reduction can bring in a type after the analysis decided, for lack of it, what a comparison with it says: a table the
// compiler writes from the program's own types names its properties' types. Only then is the type known, so the analysis
// runs again and is told of it. Each such run knows a type more, of the finitely many the program names.
// A later rewrite can also hide why code was left out, a null test inside a call for one, and the analysis then takes the code
// to be back. Such a program is analyzed again with no code left out that way, except where the compile verifies itself: there
// it fails, so that what the analysis could not follow is found.
internal sealed class RepeatedAnalysisPlanner : IRepeatedAnalysisPlanner
{
    public RepeatedAnalysis? Plan(AnalysisAttempt attempt, UnsettledProgramException unsettled, bool verifies)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(unsettled);
        var made = unsettled.MadeTypes.Except(attempt.MadeTypes).ToImmutableArray();
        if (!made.IsEmpty)
        {
            return new(attempt with { MadeTypes = attempt.MadeTypes.AddRange(made) },
                $"analysis that knows {string.Join(", ", made.Select(static type => type.CanonicalName))} ({unsettled.Diagnostic.Message})");
        }
        if (verifies || attempt.Settings.UntakenBranchElimination != UntakenBranchEliminationPolicy.WholeProgram) return null;
        return new(attempt with { Settings = attempt.Settings with { UntakenBranchElimination = UntakenBranchEliminationPolicy.Disabled } },
            $"analysis with no code left out ({unsettled.Diagnostic.Message})");
    }
}
