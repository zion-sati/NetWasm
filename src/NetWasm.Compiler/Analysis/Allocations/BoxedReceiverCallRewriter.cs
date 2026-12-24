// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations;

// `((ISpanFormattable)value).TryFormat(...)` on a type parameter compiles to
// box, castclass and callvirt. Once the parameter is a value type, the box only
// carries a copy of the value to the method the call reaches: a local holds the
// copy instead, and the call becomes the constrained call it would be on the
// value, which ConstrainedCallRewriter binds to that method directly: the value
// type's own, or the one it inherits (System.Enum's for an enum, ValueType's or
// Object's) or a default interface method, called on a box of the copy. Either
// way the call has one target, where callvirt on the box dispatched over every
// type that implements the interface (at O0, which narrows no receivers, that
// reached each such type's formatting and the host imports behind it). .NET's
// JIT removes such boxes when it devirtualizes the call.
internal sealed class BoxedReceiverCallRewriter(
    IBoxedReceiverSiteFinder sites,
    IBoxedReceiverSplicer splicer) : IMethodRewriteRule
{
    private readonly IBoxedReceiverSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IBoxedReceiverSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _sites.Find(body);
        return found.Count == 0 ? body : _splicer.Splice(body, found);
    }
}
