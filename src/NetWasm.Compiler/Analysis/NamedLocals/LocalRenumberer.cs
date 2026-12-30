// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NamedLocals;

internal sealed class LocalRenumberer : ILocalRenumberer
{
    public CilMethodBody Renumber(CilMethodBody body, LocalSlots slots)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(slots);
        var instructions = body.Instructions.Select(instruction => instruction is
        {
            Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
            Operand: CilOperand.Index { Value: var local },
        }
            ? instruction with { Operand = new CilOperand.Index(slots.Index[local]) }
            : instruction);
        return body with
        {
            Instructions = [.. instructions],
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => region.PassThroughLocal is { } local
                ? region with { PassThroughLocal = slots.Index[local] }
                : region)],
            Locals = [.. slots.First.Select(local => body.Locals[local])],
            LocalSignatureTypes = [.. slots.First.Select(local => body.LocalSignatureTypes[local])],
            PinnedLocals = [.. body.PinnedLocals.Select(local => slots.Index[local])],
        };
    }
}
