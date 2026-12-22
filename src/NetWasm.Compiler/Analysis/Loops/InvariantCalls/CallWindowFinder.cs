// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class CallWindowFinder(IWindowOperandRefuser refuser) : ICallWindowFinder
{
    // What the instructions a window may hold pop and push: constants, locals, arguments, arithmetic and conversions
    // between floating values.
    private static readonly FrozenDictionary<CilOperation, (int Pops, int Pushes)?> Shapes =
        new (CilOperation[] Operations, (int Pops, int Pushes)? Shape)[]
        {
            ([CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64,
                CilOperation.LoadLocal, CilOperation.LoadArgument], (0, 1)),
            ([CilOperation.Add, CilOperation.Subtract, CilOperation.Multiply, CilOperation.Divide], (2, 1)),
            ([CilOperation.Negate, CilOperation.ConvertFloat32, CilOperation.ConvertFloat64], (1, 1)),
        }
        .SelectMany(static group => group.Operations.Select(operation => KeyValuePair.Create(operation, group.Shape)))
        .ToFrozenDictionary();

    private readonly IWindowOperandRefuser _refuser = refuser ?? throw new ArgumentNullException(nameof(refuser));

    public int? Find(CallHoistingState state, int start, int call, int count, HashSet<(bool Argument, int Index)> written,
        Dictionary<int, int?> windows)
    {
        var needed = count;
        for (var index = call - 1; index >= start && needed > 0; index--)
        {
            // A run an enclosing loop moved is the load of its local, one value no loop writes. A window holds no branch,
            // so it lies wholly inside this loop or wholly outside, and the walk back meets its call first.
            if (state.Hoisted.TryGetValue(index, out var movedFirst))
            {
                if (--needed == 0) return movedFirst;
                index = movedFirst;
                continue;
            }
            var instruction = state.Instructions[index];
            // A pure call looked at before leaves one value from its own window, which no later move touched: a move
            // that took an argument of it took the call too.
            if (windows.TryGetValue(index, out var inner))
            {
                if (inner is not { } innerFirst) return null;
                if (--needed == 0) return innerFirst;
                index = innerFirst;
                continue;
            }
            if (Shapes.GetValueOrDefault(instruction.Operation) is not { } shape || _refuser.Refuses(state, index, written))
            {
                return null;
            }
            needed += shape.Pops - shape.Pushes;
            if (needed == 0) return index;
        }
        return null;
    }
}
