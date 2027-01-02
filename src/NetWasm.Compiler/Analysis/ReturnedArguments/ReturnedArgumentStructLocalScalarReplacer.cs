// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// Splits struct locals as the replacer it decorates does, once the calls that need them, or any other variable, in memory have
// been changed to return them.
internal sealed class ReturnedArgumentStructLocalScalarReplacer(IStructLocalScalarReplacer replacer, IMethodRewriteRule calls) : IStructLocalScalarReplacer
{
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));
    private readonly IMethodRewriteRule _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _replacer.Rewrite(_calls.Rewrite(body));
    }
}
