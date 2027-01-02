// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// The boxes replaced once each is stored where it is made, and then what gains from that. Where none is replaced, the body
// stays as it was.
internal sealed class StoredBoxReplacer(IMethodRewriteRule stores, INonEscapingAllocationReplacer boxes, IMethodRewriteRule followUps) : INonEscapingAllocationReplacer
{
    private readonly IMethodRewriteRule _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly INonEscapingAllocationReplacer _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));
    private readonly IMethodRewriteRule _followUps = followUps ?? throw new ArgumentNullException(nameof(followUps));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.Box)) return body;
        var stored = _stores.Rewrite(body);
        var replaced = _boxes.Rewrite(stored);
        return ReferenceEquals(replaced, stored) ? body : _followUps.Rewrite(replaced);
    }
}
