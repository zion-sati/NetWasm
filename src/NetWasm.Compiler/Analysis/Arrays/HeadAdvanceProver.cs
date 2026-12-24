// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IHeadAdvanceProver
{
    // Whether a reference set one step before the counter's element at the loop's entry, and moved a step at its head,
    // holds the counter's element at each access.
    bool Proves(MethodBranchLayout layout, InnermostLoop loop, LoopCounter counter, ImmutableArray<ArrayElementAccess> accesses);
}

// The head's advance reads a 32-bit add's result, so an access needs no zero-extension on x64, as an advance by the
// counter's update would. It is right when each trip from the head to the backward branch runs the update once, after
// every access: the accesses all come before the update, no branch before the update lands after it (where it would
// skip it), and the loop is entered at its head or after the update, so entering never skips the head's advance
// without also skipping the update.
internal sealed class HeadAdvanceProver : IHeadAdvanceProver
{
    public bool Proves(MethodBranchLayout layout, InnermostLoop loop, LoopCounter counter, ImmutableArray<ArrayElementAccess> accesses)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(counter);
        return (loop.Entry == loop.Head || loop.Entry > counter.Store) &&
            accesses.All(access => access.Operation < counter.Load) &&
            !Enumerable.Range(loop.Head, counter.Load - loop.Head)
                .Any(index => layout.Targets[index] > counter.Load && layout.Targets[index] <= loop.Back);
    }
}
