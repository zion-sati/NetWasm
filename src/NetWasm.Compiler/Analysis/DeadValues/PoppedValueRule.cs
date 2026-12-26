// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DeadValues;

// Inlining leaves values that are only popped, as the null that stands for a lambda's unread target, pushed before the
// lambda's arguments and popped after them. The loop rules follow no value nothing reads, so it goes ahead of them. A body
// that pops nothing costs one look at its instructions.
internal sealed class PoppedValueRule(IDeadValueEliminator deadValues) : IMethodRewriteRule
{
    private readonly IDeadValueEliminator _deadValues = deadValues ?? throw new ArgumentNullException(nameof(deadValues));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Pop) ? _deadValues.Rewrite(body) : body;
    }
}
