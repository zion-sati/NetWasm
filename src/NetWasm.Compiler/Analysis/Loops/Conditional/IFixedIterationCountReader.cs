// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

internal interface IFixedIterationCountReader
{
    // How often the loop entered by the branch at index jump runs when nothing leaves it early, zero or less for never; null
    // when its counter does not start at a constant or its end is not one.
    long? Read(ImmutableArray<CilInstruction> instructions, int jump, ElementwiseLoopHeader header);
}
