// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

// The locals and arguments some address of which escapes.
internal sealed record EscapingSlots(ImmutableHashSet<int> Locals, ImmutableHashSet<int> Arguments)
{
    // Whether the local or argument the instruction loads, stores or takes the address of has an address that escapes.
    public bool Contains(CilInstruction access) => access.Operation switch
    {
        CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress =>
            Locals.Contains(CilOperandReader.GetIndex(access)),
        CilOperation.LoadArgument or CilOperation.StoreArgument or CilOperation.LoadArgumentAddress =>
            Arguments.Contains(CilOperandReader.GetIndex(access)),
        _ => throw new ArgumentException($"{access.Operation} names no local or argument.", nameof(access)),
    };
}
