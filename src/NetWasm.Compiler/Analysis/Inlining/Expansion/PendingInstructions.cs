// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// The instructions inlining has written so far, counting those that are not nops.
internal sealed class PendingInstructions(int capacity)
{
    private readonly List<PendingInstruction> _items = new(capacity);

    internal int Count => _items.Count;

    internal int Instructions { get; private set; }

    internal PendingInstruction this[int index]
    {
        get => _items[index];
        set
        {
            Instructions += Counts(value) - Counts(_items[index]);
            _items[index] = value;
        }
    }

    internal void Add(PendingInstruction item)
    {
        _items.Add(item);
        Instructions += Counts(item);
    }

    private static int Counts(PendingInstruction item) => item.Instruction.Operation == CilOperation.Nop ? 0 : 1;
}
