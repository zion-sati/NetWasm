// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The paths once the code a protected block starts with is out of it, and where there are none, those of the body as it is:
// an iterator asked for its enumerator there may be a copy of itself or not, and a path from that choice ends inside the
// block, whose handler reads the object on every path.
internal sealed class IdleStartPathSplitter(IObjectPathSplitter paths, IMethodRewriteRule starts) : IObjectPathSplitter
{
    private readonly IObjectPathSplitter _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IMethodRewriteRule _starts = starts ?? throw new ArgumentNullException(nameof(starts));

    public CilMethodBody Split(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var moved = _starts.Rewrite(body);
        if (!ReferenceEquals(moved, body))
        {
            var split = _paths.Split(moved);
            if (!ReferenceEquals(split, moved)) return split;
        }

        // Outside the block the object is new on every way to its uses, which the handler no longer sees before it is there.
        var whole = _paths.Split(body);
        return ReferenceEquals(whole, body) ? moved : whole;
    }
}
