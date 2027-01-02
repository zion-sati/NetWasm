// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;

namespace NetWasm.Compiler.Analysis.SettledPrograms;

// The analysis of a program whose bodies are settled: every other reduction would rewrite them to something the compile
// does not emit.
internal sealed class CutReductionSelector : IProgramReductionSelector
{
    public IReachableProgramReducer Select(IReachableProgramReducer every, IReachableProgramReducer cuts)
    {
        ArgumentNullException.ThrowIfNull(every);
        ArgumentNullException.ThrowIfNull(cuts);
        return cuts;
    }
}
