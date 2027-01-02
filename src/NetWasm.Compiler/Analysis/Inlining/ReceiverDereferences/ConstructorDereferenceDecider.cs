// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.ReceiverDereferences;

// newobj of a value type runs its constructor on storage nothing else has seen, so what the constructor stores there
// before it throws is lost with it: List<T>.Enumerator's constructor stores the list and clears its index and current
// element, and then reads the list's version. The constructor is read in a straight line from its start, through loads
// of arguments and constants and through stores and initobj of its own fields. A read inside a try does not count, as the
// constructor's own handler would see what it throws.
internal sealed class ConstructorDereferenceDecider : IConstructorDereferenceDecider
{
    public bool DereferencesFirst(CilMethodBody constructor, IReadOnlySet<int> arguments)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(arguments);
        // The two operations before the current one, past nops.
        CilInstruction? below = null;
        CilInstruction? top = null;
        foreach (var instruction in constructor.Instructions)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    continue;
                case CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadNull:
                case CilOperation.StoreField when Argument(below) == 0:
                case CilOperation.LoadFieldAddress when Argument(top) == 0:
                // Only the address of a field of the storage gets here.
                case CilOperation.InitializeObject when top?.Operation == CilOperation.LoadFieldAddress:
                    (below, top) = (top, instruction);
                    continue;
                case CilOperation.LoadField:
                    return Argument(top) is { } argument && arguments.Contains(argument) &&
                        !constructor.ExceptionRegions.Any(region => region.Protects(instruction.Offset));
                default:
                    return false;
            }
        }
        return false;
    }

    private static int? Argument(CilInstruction? instruction) =>
        instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } ? argument : null;
}
