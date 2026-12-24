// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

internal interface IThreeWayTestReader
{
    // The test of the value the instruction before `first` pushes, in its block, or null where there is none. `blocks`
    // gives each instruction's block.
    ThreeWayTest? Read(ImmutableArray<CilInstruction> instructions, int[] blocks, int first);
}
