// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A store of what another local holds, as it is or moved by numbers: Concat asks for the sequence at its state less 1.
internal sealed class MovedSourceReader(IStoredSourceReader copies) : IStoredSourceReader
{
    private readonly IStoredSourceReader _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public int? Read(ImmutableArray<CilInstruction> instructions, int store)
    {
        var at = store;
        while (at > 2 && instructions[at - 1].Operation is CilOperation.Add or CilOperation.Subtract && instructions[at - 2].Operation == CilOperation.LoadInt32) at -= 2;
        // One moved on from itself counts.
        return _copies.Read(instructions, at) is { } source && (at == store || !new CilOperand.Index(source).Equals(instructions[store].Operand)) ? source : null;
    }
}
