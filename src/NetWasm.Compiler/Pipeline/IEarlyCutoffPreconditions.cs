// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

internal interface IEarlyCutoffPreconditions
{
    // Why the early cutoff cannot apply whatever the edited methods add, or null when nothing rules it out.
    string? Unmet(CompilationInputObservation observation);
}
