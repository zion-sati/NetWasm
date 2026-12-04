// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IEffectFreeEntryPaths
{
    // Whether every path from the method's entry to each of the instructions at these indices runs only instructions
    // whose effects are reading state and throwing: starting the method over from its entry there does what it would
    // have done.
    bool Reach(CilMethodBody body, IReadOnlyList<int> indices);
}
