// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Splitting;

internal interface IStubbingMethodBodyReaderFactory
{
    // The reader the analysis takes: the given one, or, for a code-splitting partition analysis, one that replaces the
    // bodies of a piece's lambdas (StubbingMethodBodyReader).
    IMethodBodyReader Create(IMethodBodyReader bodies, CodeSplittingStubs? stubs);
}

internal sealed class StubbingMethodBodyReaderFactory : IStubbingMethodBodyReaderFactory
{
    public IMethodBodyReader Create(IMethodBodyReader bodies, CodeSplittingStubs? stubs)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        return stubs is null ? bodies : new StubbingMethodBodyReader(bodies, stubs);
    }
}
