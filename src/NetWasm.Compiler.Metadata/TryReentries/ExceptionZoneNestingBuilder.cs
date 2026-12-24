// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class ExceptionZoneNestingBuilder : IExceptionZoneNestingBuilder
{
    public ExceptionZoneNesting? Build(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilExceptionRegion> regions)
    {
        var ranges = regions
            .SelectMany(ExceptionZone.AllOf)
            .Distinct()
            .GroupBy(zone => zone.Range)
            .ToArray();
        var nesting = ProtectedRangeNesting.Build(
            [.. ranges.Select(range => (range.Key.Start, range.Key.End))],
            [.. instructions.Select(instruction => instruction.Offset)]);
        if (nesting is null) return null;
        var innermostAt = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            innermostAt[instructions[index].Offset] = nesting.Innermost[index];
        }
        return new([.. ranges.Select(range => range.ToArray())], nesting.Parents, innermostAt);
    }
}
