// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class UntrackedSlotFinder : IUntrackedSlotFinder
{
    // Slots whose address the method takes, or that a handler or filter stores.
    public IReadOnlySet<int> Find(CilMethodBody body, int arguments)
    {
        var untracked = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            var slot = instruction.Operation switch
            {
                CilOperation.LoadArgumentAddress => ((CilOperand.Index)instruction.Operand).Value,
                CilOperation.LoadLocalAddress => arguments + ((CilOperand.Index)instruction.Operand).Value,
                CilOperation.StoreArgument when InHandler(body, instruction.Offset) => ((CilOperand.Index)instruction.Operand).Value,
                CilOperation.StoreLocal when InHandler(body, instruction.Offset) => arguments + ((CilOperand.Index)instruction.Operand).Value,
                _ => -1,
            };
            if (slot >= 0) untracked.Add(slot);
        }
        return untracked;
    }

    private static bool InHandler(CilMethodBody body, int offset) => body.ExceptionRegions.Any(region =>
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength ||
        region.FilterOffset is { } filter && offset >= filter && offset < region.HandlerOffset);
}
