// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

// The root slots written before a loop begins, each with the variable whose value it holds for the whole loop, and the
// blocks inside the loop: every edge into them from outside it passes those writes.
internal sealed record LoopRootPublication(
    StructuredRegion Region,
    ImmutableHashSet<StructuredBlockId> Blocks,
    ImmutableArray<LoopRoot> Roots);

internal readonly record struct LoopRoot(int Slot, RootSource Source);
