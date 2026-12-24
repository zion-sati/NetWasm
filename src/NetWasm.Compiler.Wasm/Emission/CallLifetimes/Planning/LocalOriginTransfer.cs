// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal sealed class LocalOriginTransfer : ILocalOriginTransfer
{
    public void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> origins, bool inLoop)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(origins);
        if (instruction.Operation != CilOperation.StoreLocal)
        {
            return;
        }
        var local = CilOperandReader.GetIndex(instruction);
        if (inLoop && candidates.Contains(local))
        {
            origins.Add(local);
        }
        else
        {
            origins.Remove(local);
        }
    }
}
