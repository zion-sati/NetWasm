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
    IRareBlockLoopFinder loops, IRareBlockMover mover, IMovedProofCarrier proofs, ILoopInvariantSlotVersioner versions, bool enabled) : IMethodRewriteRule
{
    private readonly IRareBlockLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IRareBlockMover _mover = mover ?? throw new ArgumentNullException(nameof(mover));
    private readonly IMovedProofCarrier _proofs = proofs ?? throw new ArgumentNullException(nameof(proofs));
    private readonly ILoopInvariantSlotVersioner _versions = versions ?? throw new ArgumentNullException(nameof(versions));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return enabled && _loops.Find(body) is { } found
            ? _versions.Rewrite(_proofs.Carry(body, _mover.Move(body, found.Layout, found.Loops)))
            : body;
    }
}
