// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

// A structured method's source instructions once they are known to be strictly ordered and unique: in order, by offset,
// and the offsets alone, in which the source range of a block is found by search.
internal sealed record StructuredSourceIndex(
    ImmutableArray<CilInstruction> Instructions,
    IReadOnlyDictionary<int, CilInstruction> ByOffset,
    ImmutableArray<int> Offsets);
