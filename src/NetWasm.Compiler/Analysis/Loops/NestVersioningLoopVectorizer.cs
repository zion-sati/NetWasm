// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A nest one test covers is versioned before its inner loop gets vectors: with them ahead of the inner loop, the nest is no
// longer one that can be, so every iteration of the outer loop would test the inner loop's addresses again and check its own.
// Where the inner loop turns out too short for a vector, as when a caller's constant bounds it, the nest is all that is left.
internal sealed class NestVersioningLoopVectorizer(IByRefLoopVersioner nests, IElementwiseLoopVectorizer loops) : IElementwiseLoopVectorizer
{
    private readonly IByRefLoopVersioner _nests = nests ?? throw new ArgumentNullException(nameof(nests));
    private readonly IElementwiseLoopVectorizer _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var vectorized = _loops.Rewrite(body);
        // Nests without such a loop wait for the versioner's own turn.
        if (ReferenceEquals(vectorized, body)) return body;
        var versioned = _nests.Rewrite(body);
        return ReferenceEquals(versioned, body) ? vectorized : _loops.Rewrite(versioned);
    }
}
