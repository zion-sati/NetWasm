// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class EnteredTryFinder : IEnteredTryFinder
{
    public IReadOnlySet<ExceptionZone> Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> regions,
        IReadOnlyDictionary<int, TryReentry> reentries)
    {
        var triesByStart = regions.Select(ExceptionZone.TryOf).Distinct()
            .GroupBy(zone => zone.Start)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var entered = new HashSet<ExceptionZone>(reentries.Values.Select(reentry => reentry.Try));
        foreach (var instruction in instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target } && instruction.Operation != CilOperation.Leave)
            {
                Add(new(instruction.Offset, instruction.Offset + 1), target);
            }
        }
        foreach (var reentry in reentries.Values) Add(reentry.Try.Range, reentry.Target);
        return entered;

        // The outermost try starting at the target that the transfer's source is outside.
        void Add(CodeRange source, int target)
        {
            ExceptionZone? outermost = null;
            foreach (var zone in triesByStart.GetValueOrDefault(target, []))
            {
                if (!zone.Covers(source) && (outermost is not { } current || zone.End > current.End)) outermost = zone;
            }
            if (outermost is { } found) entered.Add(found);
        }
    }
}
