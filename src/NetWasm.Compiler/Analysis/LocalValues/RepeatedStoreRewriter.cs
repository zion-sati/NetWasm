// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Drops a store of the value its local holds already, whichever way control came, and what pushed it. An iterator keeps its
// place in a state it counts on, and works the element's index out of it at each step; once both are locals of one method,
// the index says so already.
internal sealed class RepeatedStoreRewriter(
    ILocalMethodReader methods, ILocalValueFlow flow, IHeldValueRunner runner, IStoredLocalValueReader stores) : IMethodRewriteRule
{
    private readonly ILocalMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ILocalValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IHeldValueRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IStoredLocalValueReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var method = _methods.Read(body);
        var dropped = _flow.Find(method).SelectMany(block => Repeated(method, block)).ToHashSet();
        return dropped.Count == 0
            ? body
            : RenumberedInstructions.Splice(body, [.. body.Instructions.Select(instruction =>
                dropped.Contains(instruction.Offset) ? new List<CilInstruction>() : [instruction])]);
    }

    // The offsets of the block's repeated stores and of what pushes their values.
    private IEnumerable<int> Repeated(LocalMethod method, LocalBlock block)
    {
        var held = block.Held.ToArray();
        for (var index = 0; index < block.Code.Length; index++)
        {
            if (block.Code[index] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } }) continue;
            var value = _runner.Run(method, block.Code, index, held);
            if (value == held[stored] && _stores.Read(method, block.Code, index) is { First: var first })
            {
                foreach (var instruction in block.Code[first..(index + 1)]) yield return instruction.Offset;
            }
            held[stored] = value;
        }
    }
}
