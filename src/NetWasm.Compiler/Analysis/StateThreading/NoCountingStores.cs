// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// For methods whose counters are those of their loops: a path for the number one starts at is an iteration copied.
internal sealed class NoCountingStores : ICountingStoreFinder
{
    public ImmutableHashSet<int> Find(ImmutableArray<CilInstruction> instructions) => [];
}
