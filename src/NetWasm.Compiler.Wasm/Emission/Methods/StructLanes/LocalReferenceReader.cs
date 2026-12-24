// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class LocalReferenceReader : ILocalReferenceReader
{
    public IReadOnlyDictionary<int, LocalReferences> Read(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var references = new Dictionary<int, LocalReferences>();
        foreach (var block in method.Blocks.Values)
        {
            foreach (var instruction in block.Instructions)
            {
                if (instruction.Operation is not (CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress))
                {
                    continue;
                }
                var local = CilOperandReader.GetIndex(instruction);
                references[local] = references.TryGetValue(local, out var found)
                    ? new(found.Count + 1, found.Block == block.Id ? found.Block : null)
                    : new(1, block.Id);
            }
        }
        return references;
    }
}
