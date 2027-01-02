// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Contradictions;

namespace NetWasm.Compiler.Pipeline;

internal interface IRepeatedAnalysisPlanner
{
    // The analysis that may settle the program this one did not, or null where none is left to try.
    RepeatedAnalysis? Plan(AnalysisAttempt attempt, UnsettledProgramException unsettled, bool verifies);
}
