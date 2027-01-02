// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Finds the stackalloc blocks that a method can keep in its own frame: the size of each, by its instruction's offset.
internal interface IFixedStackBlockFinder
{
    ImmutableSortedDictionary<int, int> Find(StructuredMethod method);
}
