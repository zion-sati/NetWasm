// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal sealed class HandledLocalFinder(IHandlerCodeReader handlers) : IHandledLocalFinder
{
    private readonly IHandlerCodeReader _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public ImmutableHashSet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var inside = _handlers.Read(body, body.Instructions.Select(static instruction => instruction.Offset));
        return
        [
            .. body.Instructions.Where((instruction, index) => inside[index] && instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal)
                .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value),
        ];
    }
}
