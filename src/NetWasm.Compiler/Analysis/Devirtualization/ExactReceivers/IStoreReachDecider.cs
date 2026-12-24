// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IStoreReachDecider
{
    // Whether the store at `store` runs before the load at `load` on every path reaching it.
    bool Reaches(CilMethodBody body, IReadOnlyDictionary<int, int> blocks, DominatorTree dominators, int store, int load);
}
