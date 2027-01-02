// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A place in the threaded method's code: the block whose place it is, or null for a copy, and the point whose code goes
// there, or null when no path runs the block.
internal readonly record struct StatePlace(BasicBlock? Block, StatePoint? Point)
{
    // Whether it follows the method's own blocks.
    public bool AtEnd { get; init; }
}
