// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading;

// A value on the stack while a block runs: its number when known, whether it comes from the state, and where among the
// instructions kept the one that pushed it is, or null when it came in with the point and nothing pushed it.
internal readonly record struct StateValue(int? Number, bool FromState, int? Pushed)
{
    // Known from the point alone: an instruction that takes it would find nothing on the stack.
    public bool OnlyKnown => FromState && Pushed is null;
}
