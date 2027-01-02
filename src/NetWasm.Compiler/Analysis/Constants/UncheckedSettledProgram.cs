// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

// Null Object: a compile that leaves out no code has nothing to check.
internal sealed class UncheckedSettledProgram : ISettledProgramChecker
{
    internal static UncheckedSettledProgram Instance { get; } = new();

    public bool Check(ReachableProgram program, ReachabilityRoots roots) => true;
}
