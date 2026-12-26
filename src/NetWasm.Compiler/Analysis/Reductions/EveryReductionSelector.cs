// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.Reductions;

// The analysis of the program a compile emits.
internal sealed class EveryReductionSelector : IProgramReductionSelector
{
    public IReachableProgramReducer Select(IReachableProgramReducer every, IReachableProgramReducer cuts)
    {
        ArgumentNullException.ThrowIfNull(every);
        ArgumentNullException.ThrowIfNull(cuts);
        return every;
    }
}
