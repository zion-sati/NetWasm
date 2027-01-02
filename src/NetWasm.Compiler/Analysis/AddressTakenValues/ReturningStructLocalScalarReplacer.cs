// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// An inlined method that returns a struct in two places, as AsSpan returns the empty span or the span it builds, leaves both
// to one ret. Each way then returns its own: a ret in the block that builds the struct returns its fields from locals, where
// one that several ways lead to takes a whole struct from memory.
internal sealed class ReturningStructLocalScalarReplacer(IStructLocalScalarReplacer inner, IMethodRewriteRule returns)
    : IStructLocalScalarReplacer
{
    private readonly IStructLocalScalarReplacer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IMethodRewriteRule _returns = returns ?? throw new ArgumentNullException(nameof(returns));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var signature = body.MethodInstance?.Signature ?? body.Method.Signature;
        if (signature.ReturnType != CliValueKind.ValueType) return _inner.Rewrite(body);
        var returning = _returns.Rewrite(body);
        var split = _inner.Rewrite(returning);
        // Without a split the ways gain nothing from a ret each.
        return ReferenceEquals(split, returning) ? body : split;
    }
}
