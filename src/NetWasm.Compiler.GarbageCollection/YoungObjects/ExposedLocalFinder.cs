// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

internal sealed class ExposedLocalFinder : IExposedLocalFinder
{
    public IReadOnlySet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var exposed = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operation == CilOperation.LoadLocalAddress) exposed.Add(((CilOperand.Index)instruction.Operand).Value);
        }
        return exposed;
    }
}
