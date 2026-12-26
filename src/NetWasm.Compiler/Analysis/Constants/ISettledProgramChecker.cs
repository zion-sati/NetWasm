// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

internal interface ISettledProgramChecker
{
    // Whether the program no reduction changes any more stands as it is; false where it has to be built again.
    bool Check(ReachableProgram program, ReachabilityRoots roots);
}
