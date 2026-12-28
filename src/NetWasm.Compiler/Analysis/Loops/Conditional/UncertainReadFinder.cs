// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The entry checks an array's index at both ends of the loop, so those elements are there whichever iterations read them.
internal sealed class UncertainReadFinder : IUncertainReadFinder
{
    public IReadOnlyList<Element> Find(IEnumerable<ElementwiseNode> always, IEnumerable<ElementwiseNode> rest, bool early)
    {
        ArgumentNullException.ThrowIfNull(always);
        ArgumentNullException.ThrowIfNull(rest);
        var certain = always.SelectMany(Elements).ToArray();
        var read = early ? [] : certain.Select(Place).ToHashSet();
        return [.. certain.Concat(rest.SelectMany(Elements)).Where(element => element.Span is not null && !read.Contains(Place(element)))];
    }

    private static (CilOperation, CilOperand, int, string) Place(Element element) =>
        (element.Array.Operation, element.Array.Operand, element.Offset, element.Type.CanonicalName);
}
