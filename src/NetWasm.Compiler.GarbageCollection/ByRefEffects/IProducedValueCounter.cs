// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Counts the values an instruction leaves on the stack, a duplicate's copy alone.
internal interface IProducedValueCounter
{
    int Count(CilInstruction instruction);
}
