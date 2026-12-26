// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.Reductions;

// Which of a program's reductions an analysis runs: every one its settings ask for, or only the cuts, those of them that
// take away code nothing can run and leave every other instruction as it was.
internal interface IProgramReductionSelector
{
    IReachableProgramReducer Select(IReachableProgramReducer every, IReachableProgramReducer cuts);
}
