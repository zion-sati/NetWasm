// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Of the arguments that are what the caller passed all along, as a constructor's own object is.
internal sealed class ArgumentLoadFinder : IObjectLoadFinder
{
    public IEnumerable<ObjectLoad> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var changed = body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress)
            .Select(ArgumentOf).ToHashSet();
        return Enumerable.Range(0, body.Instructions.Length)
            .Where(index => body.Instructions[index].Operation == CilOperation.LoadArgument && !changed.Contains(ArgumentOf(body.Instructions[index])))
            .Select(static index => new ObjectLoad(index, []));
    }

    private static int ArgumentOf(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
