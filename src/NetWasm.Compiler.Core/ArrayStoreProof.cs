// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core;

// The element stores of one immutable method snapshot that cannot throw ArrayTypeMismatchException: those whose array's
// static element type is its actual one on every path to them. Offsets are meaningful only for that snapshot.
public sealed record ArrayStoreProof(ImmutableArray<CilInstruction> Instructions, ImmutableHashSet<int> ExactStores)
{
    public bool ProvesExact(ImmutableArray<CilInstruction> instructions, CilInstruction store) =>
        Instructions == instructions && InstructionSnapshots.Contains(Instructions, store) && ExactStores.Contains(store.Offset);
}
