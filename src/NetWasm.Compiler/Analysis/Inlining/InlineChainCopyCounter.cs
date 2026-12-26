// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// The method being compiled is one copy of itself, and each inlining of the callee on the call's chain is another. As in
// .NET's JIT, the exact instantiation recurses; another instantiation of the same method does not.
internal sealed class InlineChainCopyCounter : IInlinedCopyCounter
{
    public InlinedCopies Count(MethodInstanceModel caller, CilInstruction call, MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(callee);
        var name = callee.CanonicalName;
        var copies = default(InlinedCopies);
        var bodies = 0;
        for (var link = call.InlinedFrom; link is not null; link = link.Outer)
        {
            bodies++;
            if (string.Equals(link.Method, name, StringComparison.Ordinal))
            {
                copies = new(copies.OfCallee + 1, bodies);
            }
        }
        return string.Equals(caller.CanonicalName, name, StringComparison.Ordinal) ? new(copies.OfCallee + 1, bodies + 1) : copies;
    }
}
