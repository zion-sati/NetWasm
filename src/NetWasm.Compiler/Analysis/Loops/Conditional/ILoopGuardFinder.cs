// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface ILoopGuardFinder
{
    // The conditions of the loop's body; null when it has none, or control flow beyond them.
    LoopGuards? Find(ElementwiseLoopHeader loop);
}
