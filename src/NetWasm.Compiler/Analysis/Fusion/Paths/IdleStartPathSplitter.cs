// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The split paths, and where there are none, those once the code a protected block starts with is out of it: an iterator
// asked for its enumerator there may be a copy of itself or not, and a path from that choice ends inside the block. Only
// then, as code in another place can keep an iterator whose loop is known where it is.
internal sealed class IdleStartPathSplitter(IObjectPathSplitter paths, IMethodRewriteRule starts) : IObjectPathSplitter
{
    private readonly IObjectPathSplitter _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IMethodRewriteRule _starts = starts ?? throw new ArgumentNullException(nameof(starts));

    public CilMethodBody Split(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var split = _paths.Split(body);
        if (!ReferenceEquals(split, body)) return split;
        var moved = _starts.Rewrite(body);
        if (ReferenceEquals(moved, body)) return body;
        split = _paths.Split(moved);
        return ReferenceEquals(split, moved) ? body : split;
    }
}
