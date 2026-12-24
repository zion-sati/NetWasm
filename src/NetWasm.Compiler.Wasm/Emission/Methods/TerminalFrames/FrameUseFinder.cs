// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class FrameUseFinder : IFrameUseFinder
{
    public IReadOnlySet<StructuredBlockId>? Find(StructuredMethod method, ValueFrameLayout layout,
        IReadOnlySet<StructuredBlockId> blocks)
    {
        var scalars = layout.SpilledScalarLocals;
        var required = new HashSet<StructuredBlockId>();
        var temporaryOffsets = layout.TemporaryOffsets.Keys.ToHashSet();
        var observedTemporaries = new HashSet<int>();
        foreach (var block in blocks)
        {
            foreach (var instruction in method.Blocks[block].Instructions)
            {
                if (instruction.Operation == CilOperation.LocalAllocate)
                {
                    return null;
                }
                if (temporaryOffsets.Contains(instruction.Offset))
                {
                    observedTemporaries.Add(instruction.Offset);
                    required.Add(block);
                }
                if (instruction.Operation == CilOperation.LoadArgumentAddress &&
                    layout.ArgumentOffsets.ContainsKey(CilOperandReader.GetIndex(instruction)))
                {
                    required.Add(block);
                    continue;
                }
                if (instruction.Operation is not (CilOperation.LoadLocal or
                    CilOperation.StoreLocal or CilOperation.LoadLocalAddress))
                {
                    continue;
                }
                var local = CilOperandReader.GetIndex(instruction);
                if (layout.LocalOffsets.ContainsKey(local) &&
                    (!scalars.Contains(local) || instruction.Operation == CilOperation.LoadLocalAddress))
                {
                    required.Add(block);
                }
            }
        }
        if (!temporaryOffsets.SetEquals(observedTemporaries))
        {
            return null;
        }

        return required;
    }
}
