// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// The finally or fault handler of an iterator method that loops over a List clears the struct that enumerates it. Once the
// struct is a local for each field, those are stores nothing reads, and a handler left with nothing else goes, with its
// region: a loop that is left only by an exception needs no code there.
internal sealed class HandlerRemovingStructLocalScalarReplacer(IStructLocalScalarReplacer replacer, IMethodRewriteRule handlers)
    : IStructLocalScalarReplacer
{
    private readonly IStructLocalScalarReplacer _replacer = replacer ?? throw new ArgumentNullException(nameof(replacer));
    private readonly IMethodRewriteRule _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var replaced = _replacer.Rewrite(body);
        return !ReferenceEquals(replaced, body) &&
            replaced.ExceptionRegions.Any(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
                ? _handlers.Rewrite(replaced)
                : replaced;
    }
}
