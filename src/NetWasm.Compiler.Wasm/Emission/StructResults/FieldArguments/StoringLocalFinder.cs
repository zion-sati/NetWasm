// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal sealed class StoringLocalFinder : IStoringLocalFinder
{
    public int? Find(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type,
        IReadOnlySet<int> laneLocals)
    {
        var next = index + 1;
        while (next < instructions.Length && instructions[next].Operation == CilOperation.Nop)
        {
            next++;
        }
        if (next >= instructions.Length || instructions[next].Operation != CilOperation.StoreLocal)
        {
            return null;
        }
        var local = CilOperandReader.GetIndex(instructions[next]);
        var locals = method.Header.LocalSignatureTypes;
        return local < locals.Length && locals[local].CanonicalName == type.CanonicalName && !laneLocals.Contains(local)
            ? instructions[next].Offset
            : null;
    }
}
