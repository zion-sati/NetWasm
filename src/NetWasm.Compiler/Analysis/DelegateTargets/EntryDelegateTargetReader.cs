// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// The locals a method loads its known delegates' targets into on entry, as DelegateTargetHoister leaves them: a later store
// to one is another load of the same target (IDelegateTargetLoadFinder). On entry means before the first branch and outside
// any protected region, so whatever comes later runs only after the load; other rules put copies of the method's arguments
// ahead of it.
internal sealed class EntryDelegateTargetReader(IDelegateTargetLoadFinder loads) : IEntryObjectSlotReader
{
    private readonly IDelegateTargetLoadFinder _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public ImmutableHashSet<(bool IsArgument, int Index)> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loads = _loads.Find(body);
        if (loads.IsEmpty) return [];
        var entry = body.Instructions.TakeWhile(instruction => instruction.Operand is not CilOperand.BranchTarget &&
            !body.ExceptionRegions.Any(region => region.Protects(instruction.Offset))).Count();
        return [.. loads.Where(load => load.Store < entry).Select(static load => (false, load.Local))];
    }
}
