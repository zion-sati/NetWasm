// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

// A field store or an element store into a young object, or of null, which makes no reference to a young object. A store
// the followed stack is too shallow to hold the operands of is not known to need no record.
internal sealed class YoungStoreProver : IYoungStoreProver
{
    public bool Prove(CilInstruction instruction, IReadOnlyList<YoungValue> stack)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(stack);
        return instruction.Operation switch
        {
            CilOperation.StoreField => stack.Count >= 2 && (stack[^2] == YoungValue.Young || stack[^1] == YoungValue.Null),
            CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference =>
                stack.Count >= 3 && (stack[^3] == YoungValue.Young || stack[^1] == YoungValue.Null),
            CilOperation.StoreObject or CilOperation.StoreRectangularArrayElement =>
                stack.Count >= 2 && stack[^1] == YoungValue.Null,
            _ => false,
        };
    }
}
