// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

internal interface IElementwiseLoopHeaderReader
{
    // The frame of the loop whose entry jump is at jump and whose test starts at condition; null when it does not count up
    // by one to an end the loop does not change.
    ElementwiseLoopHeader? Read(ImmutableArray<CilInstruction> instructions, int jump, int condition);
}
