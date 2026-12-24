// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Reads the call an instruction makes with the origins on the stack.
internal interface IManagedCallReader
{
    ManagedCall Read(CilInstruction instruction, IReadOnlyList<ImmutableHashSet<int>> stack);
}
