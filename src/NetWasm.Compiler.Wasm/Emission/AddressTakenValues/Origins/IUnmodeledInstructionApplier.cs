// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal interface IUnmodeledInstructionApplier
{
    // The stack of addresses after an instruction a walk has no rule of its own for: what the instruction consumes
    // escapes, and what it produces is no address.
    void Apply<TOrigin>(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index,
        List<ImmutableHashSet<TOrigin>> origins, Action<ImmutableHashSet<TOrigin>> escape);
}
