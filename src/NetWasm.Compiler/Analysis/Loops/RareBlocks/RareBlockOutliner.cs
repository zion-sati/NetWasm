// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// `builder.Add(x)` in a loop, whose fields the loop keeps in locals: only the call that makes room changes them behind its back,
// and few iterations make it. In the loop it costs all of them, since what is alive across a call needs a place the call leaves
// alone. The loop left then only does what each iteration needs, and is worth a copy without the checks one test ahead of it makes
// needless.
internal sealed class RareBlockOutliner(
    IMethodBranchLayoutReader layouts, IRoslynLoopFinder loops, IRareBlockFinder blocks, IRareBlockMover mover, IMovedProofCarrier proofs,
    ILoopInvariantSlotVersioner versions, bool enabled) : IMethodRewriteRule
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IRareBlockFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IRareBlockMover _mover = mover ?? throw new ArgumentNullException(nameof(mover));
    private readonly IMovedProofCarrier _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
    private readonly ILoopInvariantSlotVersioner _versions = versions ?? throw new ArgumentNullException(nameof(versions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A protected block's code stays together. The integer checks are proven later.
        if (!enabled || !body.ExceptionRegions.IsEmpty || body.IntegerCheckProof is not null ||
            !Contains(body, CilOperation.LoadLocalAddress) || !Contains(body, CilOperation.Call))
        {
            return body;
        }
        var layout = _layouts.Read(body);
        var found = new List<RareBlockLoop>();
        var handlers = new bool[body.Instructions.Length];
        foreach (var loop in _loops.Find(layout))
        {
            if (_blocks.Find(layout, handlers, loop) is { } rare) found.Add(rare);
        }
        return found.Count == 0 ? body : _versions.Rewrite(_proofs.Carry(body, _mover.Move(body, layout, found)));
    }

    private static bool Contains(CilMethodBody body, CilOperation operation) =>
        body.Instructions.Any(instruction => instruction.Operation == operation);
}
