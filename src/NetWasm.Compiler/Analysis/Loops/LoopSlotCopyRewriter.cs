// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A local that only holds what a slot the loop doesn't change holds is read as that slot in the loop. The local's store
// stays, for whatever reads it after the loop; without one, dead store elimination drops it. A load in a protected block
// inside the loop keeps the local, as a handler can run before the copy is made.
internal sealed class LoopSlotCopyRewriter(
    IMethodBranchLayoutReader layouts,
    IRoslynLoopFinder loops,
    IAddressTakenVariableFinder addressTaken,
    ILoopSlotCopyFinder copies,
    bool enabled) : IMethodRewriteRule
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly ILoopSlotCopyFinder _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Only a read through the local gains from this.
        if (!enabled || !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Branch) ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadField))
        {
            return body;
        }

        var layout = _layouts.Read(body);
        var exposed = _addressTaken.Find(body.Instructions);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        foreach (var loop in _loops.Find(layout))
        {
            var found = _copies.Find(body, layout, loop, exposed);
            if (found.Count == 0) continue;
            rewritten ??= body.Instructions.ToBuilder();
            for (var index = loop.Jump + 1; index <= loop.End; index++)
            {
                // An enclosing loop may have read the load as its own slot already.
                if (rewritten[index] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } load &&
                    layout.Blocks[index] == layout.Blocks[loop.Jump] && found.TryGetValue(local, out var source))
                {
                    rewritten[index] = load with
                    {
                        Operation = source.IsArgument ? CilOperation.LoadArgument : CilOperation.LoadLocal,
                        Operand = new CilOperand.Index(source.Index),
                    };
                }
            }
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }
}
