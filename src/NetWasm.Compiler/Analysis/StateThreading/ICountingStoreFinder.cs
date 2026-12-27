// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface ICountingStoreFinder
{
    // The offsets of the stores that add a constant to the local they store to.
    ImmutableHashSet<int> Find(ImmutableArray<CilInstruction> instructions);
}
