// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class HeldValueCounter(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks) : IHeldValueCounter
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public int? Count(CilMethodBody body, int index)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _stacks.Validate(_graphs.Build(body)).InstructionEntryStacks.TryGetValue(body.Instructions[index].Offset, out var stack)
            ? stack.Length
            : null;
    }
}
