// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectCopyReader : IObjectCopyReader
{
    public int? Read(ObjectReplacementMethod method, int store)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Body.Instructions;
        return store > 0 && instructions[store].Operation == CilOperation.StoreLocal &&
            !method.Entries.Contains(instructions[store].Offset) &&
            instructions[store - 1] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var source } }
                ? source
                : null;
    }
}
