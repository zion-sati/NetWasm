// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface IIterationBoundsProver
{
    // Whether every iteration from start to end lies within each array: start is a constant below end, and every array is a
    // local of a known length at least end, a constant or one of those lengths.
    bool Prove(LoopFacts facts, int? start, CilInstruction[] end, CilInstruction[] arrays);
}
