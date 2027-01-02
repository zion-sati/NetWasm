// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Contradictions;

internal interface IProgramContradictionRecorder
{
    // Notes that the program holds what contradicts a fact an earlier round changed it by, for ContradictionResolvingReducer.
    void Record(string contradiction);
}
