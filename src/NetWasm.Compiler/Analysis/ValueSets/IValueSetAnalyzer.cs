// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IValueSetAnalyzer
{
    // The report on a finished program.
    ValueSetReport Analyze(ReachableProgram program, ReachabilityRoots roots);
}
