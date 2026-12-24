// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class TryEntryPointBuilder(ITryTransferTargetResolver transfers) : ITryEntryPointBuilder
{
    private readonly ITryTransferTargetResolver _transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));

    public ImmutableArray<LoweredInstruction> Build(ExceptionZone zone, TryEntryPlan plan, TryEntryPlacement placement)
    {
        var entry = new LoweredInstruction(CilOperation.Nop, new CilOperand.None());
        if (!plan.Targets.TryGetValue(zone, out var targets)) return [entry];
        var result = ImmutableArray.CreateBuilder<LoweredInstruction>(targets.Length * 6 + 2);
        result.Add(entry);
        var local = new CilOperand.Index(plan.Locals[zone]);
        var cases = placement.Entries[zone] + 1 + targets.Length * 3 + 1;
        for (var index = 0; index < targets.Length; index++)
        {
            result.Add(new(CilOperation.LoadLocal, local));
            result.Add(new(CilOperation.LoadInt32, new CilOperand.ConstantI4(index + 1)));
            result.Add(new(CilOperation.BranchIfEqual, new CilOperand.BranchTarget(cases + index * 3)));
        }
        result.Add(new(CilOperation.Branch, new CilOperand.BranchTarget(_transfers.Resolve(plan, placement, zone.Range, zone.Start))));
        foreach (var target in targets)
        {
            result.Add(new(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
            result.Add(new(CilOperation.StoreLocal, local));
            result.Add(new(CilOperation.Branch, new CilOperand.BranchTarget(_transfers.Resolve(plan, placement, zone.Range, target))));
        }
        return result.MoveToImmutable();
    }
}
