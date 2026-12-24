// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// The methods (by canonical name) whose bodies the inliner copied an instruction out of (CilInstruction.InlinedFrom),
// innermost first, out to the method being compiled, which the chain leaves out. Inlining a callee's body at a call puts
// the callee, then the call's own chain, behind the chain each of the callee's instructions brought with it, so a call
// knows every method it was inlined through, whatever key it has (CallSites).
public sealed record InlineChain(string Method, InlineChain? Outer)
{
    public string Method { get; } = Method ?? throw new ArgumentNullException(nameof(Method));

    // The chain of an instruction once the callee body it is in is copied in at a call, where outer is the callee
    // followed by the call's chain: the instruction's own chain (null for one of the callee's own instructions), then
    // outer. Only the links the instruction brought are made again; outer is shared.
    public static InlineChain Behind(InlineChain? brought, InlineChain outer)
    {
        ArgumentNullException.ThrowIfNull(outer);
        return brought is null ? outer : new(brought.Method, Behind(brought.Outer, outer));
    }

    // Whether the method is on the chain.
    public static bool Contains(InlineChain? chain, string method)
    {
        ArgumentNullException.ThrowIfNull(method);
        for (var link = chain; link is not null; link = link.Outer)
        {
            if (string.Equals(link.Method, method, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}
