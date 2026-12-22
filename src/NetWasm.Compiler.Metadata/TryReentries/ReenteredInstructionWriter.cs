// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class ReenteredInstructionWriter(
    ITryEntryPointBuilder entryPoints,
    IReentryLeaveBuilder leaves,
    ICopiedInstructionRetargeter copies) : IReenteredInstructionWriter
{
    private readonly ITryEntryPointBuilder _entryPoints = entryPoints ?? throw new ArgumentNullException(nameof(entryPoints));
    private readonly IReentryLeaveBuilder _leaves = leaves ?? throw new ArgumentNullException(nameof(leaves));
    private readonly ICopiedInstructionRetargeter _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public ImmutableArray<CilInstruction> Write(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, TryReentry> reentries,
        TryEntryPlan plan,
        TryEntryPlacement placement)
    {
        var result = ImmutableArray.CreateBuilder<CilInstruction>(placement.Length);
        foreach (var instruction in instructions)
        {
            foreach (var zone in plan.TriesAt.GetValueOrDefault(instruction.Offset, []))
            {
                foreach (var added in _entryPoints.Build(zone, plan, placement)) Add(added, instruction);
            }
            if (reentries.TryGetValue(instruction.Offset, out var reentry))
            {
                foreach (var added in _leaves.Build(reentry, plan, placement)) Add(added, instruction);
                continue;
            }
            Add(_copies.Retarget(instruction, plan, placement), instruction);
        }
        return result.MoveToImmutable();

        void Add(LoweredInstruction lowered, CilInstruction source) => result.Add(
            new CilInstruction(result.Count, result.Count + 1, lowered.Operation, lowered.Operand)
            {
                OriginalOffset = source.SourceOffset,
                CallSite = lowered.CallSite,
                InlinedFrom = source.InlinedFrom,
            });
    }
}
