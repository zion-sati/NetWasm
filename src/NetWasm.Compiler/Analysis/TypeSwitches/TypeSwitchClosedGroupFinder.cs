// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A group that opened stays. One that never opened folds, unless it lies in a group that never opened, which erases it
// with its own arm; the program cannot make its type, or the closure missed an opening.
internal sealed class TypeSwitchClosedGroupFinder : ITypeSwitchClosedGroupFinder
{
    public ClosedTypeSwitchGroups Find(string method, TypeSwitchMethod comparisons, TypeSwitchLedger switches)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(comparisons);
        ArgumentNullException.ThrowIfNull(switches);
        var groups = comparisons.Analysis.TypeSwitchGroups;
        var closed = ImmutableArray.CreateBuilder<TypeSwitchGroup>();
        var open = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        for (var group = 0; group < groups.Length; group++)
        {
            var type = groups[group].Type;
            if (comparisons.Open[group])
            {
                open.Add(type);
                continue;
            }
            // A group inside one that never opened goes with it.
            var parent = groups[group].Parent;
            if (parent >= 0 && !comparisons.Open[parent]) continue;
            if (switches.CanMake(type))
            {
                throw new InvalidOperationException(
                    $"The comparison with typeof({type.CanonicalName}) in {method} never opened, though the program can make the type.");
            }
            closed.Add(groups[group]);
        }
        return new ClosedTypeSwitchGroups(closed.ToImmutable(), open.ToImmutable());
    }
}
