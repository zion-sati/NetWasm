// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

public enum UntakenBranchEliminationPolicy
{
    Disabled,
    // Code that only an enum, bool or null value the program never has would run is left out, and the finished program is
    // checked for a value that leads to it.
    WholeProgram,
}
