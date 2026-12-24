// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal sealed class TypeComparisonRewriter(ITypeComparisonBranchDecider branches) : ITypeComparisonRewriter
{
    private readonly ITypeComparisonBranchDecider _branches = branches ?? throw new ArgumentNullException(nameof(branches));

    public CilMethodBody Rewrite(ManagedMethodBody managed, IReadOnlyList<TypeSwitchGroup> closed)
    {
        ArgumentNullException.ThrowIfNull(managed);
        ArgumentNullException.ThrowIfNull(closed);
        var source = managed.Body;
        var instructions = source.Instructions.ToBuilder();
        var claimed = new HashSet<int>();
        foreach (var group in closed)
        {
            var site = group.Site;
            for (var position = 0; position < site.Indexes.Length; position++)
            {
                if (!claimed.Add(site.Indexes[position]))
                {
                    throw new InvalidOperationException(
                        $"Two comparisons with typeof in {managed.Method.CanonicalName} rewrite instruction {site.Indexes[position]}.");
                }
                instructions[site.Indexes[position]] = site.Unequal[position];
            }
            _branches.Decide(instructions, site);
        }
        return source with { Instructions = instructions.MoveToImmutable() };
    }
}
