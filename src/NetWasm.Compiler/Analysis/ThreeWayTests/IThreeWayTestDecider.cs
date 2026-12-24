// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

internal interface IThreeWayTestDecider
{
    // The instructions, at the source's position, that test the values the comparison compares as the test does its result.
    List<CilInstruction> Decide(ThreeWayTest test, ThreeWayComparison comparison, CilInstruction source);
}
