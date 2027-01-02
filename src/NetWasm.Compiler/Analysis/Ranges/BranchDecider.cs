// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class BranchDecider(IBranchNarrower narrower) : IBranchDecider
{
    private readonly IBranchNarrower _narrower = narrower ?? throw new ArgumentNullException(nameof(narrower));

    public bool? Decide(CilOperation operation, ImmutableArray<IntegerRange?> stack)
    {
        if (RangeComparisons.Of(operation, true) is not { } taken) return null;
        var operands = operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? 1 : 2;
        var compared = stack.Skip(stack.Length - operands).Select(static range => new RangeValue(range, -1)).ToArray();
        var target = _narrower.Narrow(new([]), compared, taken);
        return target == _narrower.Narrow(new([]), compared, RangeComparisons.Of(operation, false)!.Value) ? null : target;
    }
}
