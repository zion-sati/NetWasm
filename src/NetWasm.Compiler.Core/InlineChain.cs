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

    // The method itself, where what made the link had it. Its name says as much, so two links that differ only here are
    // the same.
    public MethodInstanceModel? Copied { get; init; }

    public static InlineChain Of(MethodInstanceModel method, InlineChain? outer)
    {
        ArgumentNullException.ThrowIfNull(method);
        return new(method.CanonicalName, outer) { Copied = method };
    }

    // The chain of an instruction once the callee body it is in is copied in at a call, where outer is the callee
    // followed by the call's chain: the instruction's own chain (null for one of the callee's own instructions), then
    // outer. Only the links the instruction brought are made again; outer is shared.
    public static InlineChain Behind(InlineChain? brought, InlineChain outer)
    {
        ArgumentNullException.ThrowIfNull(outer);
        return brought is null ? outer : brought with { Outer = Behind(brought.Outer, outer) };
    }

    public bool Equals(InlineChain? other) =>
        other is not null && string.Equals(Method, other.Method, StringComparison.Ordinal) && Equals(Outer, other.Outer);

    public override int GetHashCode() => HashCode.Combine(Method, Outer);
}
