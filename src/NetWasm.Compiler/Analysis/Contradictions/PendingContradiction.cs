// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Contradictions;

// What a round's checks found (ProgramContradictionRecorder), until ContradictionResolvingReducer or
// SettledContradictionChecker takes it.
internal sealed class PendingContradiction
{
    public string? Text { get; set; }
}
