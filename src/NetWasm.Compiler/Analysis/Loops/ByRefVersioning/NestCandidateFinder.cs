// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

// Only the loops that carry the reads of a loop they hold, tested once ahead of the nest.
internal sealed class NestCandidateFinder(IByRefCandidateFinder loops) : IByRefCandidateFinder
{
    private readonly IByRefCandidateFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public List<ByRefCandidate> Find(CilMethodBody body, Dictionary<int, int> indices, HashSet<int> targets) =>
        [.. _loops.Find(body, indices, targets).Where(static loop => loop.Inners.Count != 0)];
}
