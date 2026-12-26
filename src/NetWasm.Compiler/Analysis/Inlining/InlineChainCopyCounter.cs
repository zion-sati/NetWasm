// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// The method being compiled is one copy of itself, and each inlining of the callee on the call's chain is another. As in
// .NET's JIT, the exact instantiation recurses; another instantiation of the same method does not, unless the method's own code
// built it around the copy's, which it does again at every copy.
internal sealed class InlineChainCopyCounter(IGrownCopyDetector grown) : IInlinedCopyCounter
{
    private readonly IGrownCopyDetector _grown = grown ?? throw new ArgumentNullException(nameof(grown));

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
            if (string.Equals(link.Method, name, StringComparison.Ordinal) ||
                link.Copied is { } copied && _grown.Detect(callee, copied, call.InlinedFrom))
            {
                copies = new(copies.OfCallee + 1, bodies);
            }
        }
        return string.Equals(caller.CanonicalName, name, StringComparison.Ordinal) || _grown.Detect(callee, caller, call.InlinedFrom)
            ? new(copies.OfCallee + 1, bodies + 1)
            : copies;
    }
}
