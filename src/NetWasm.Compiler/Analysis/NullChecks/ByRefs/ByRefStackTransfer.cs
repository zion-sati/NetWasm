// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class ByRefStackTransfer(
    IStackEffectResolver stackEffects,
    ISlotLoadReader loads,
    ISlotStoreRecorder stores,
    IAddressOriginReader origins,
    ILinearResultReader values) : IByRefStackTransfer
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));
    private readonly ISlotLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly ISlotStoreRecorder _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly IAddressOriginReader _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ILinearResultReader _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Transfer(CilInstruction instruction, ImmutableArray<CliValueKind> stack, CliValueKind? pushed, int block,
        ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(state);
        var held = state.Stack;
        // A branch only pops its operands; the values beneath them go on to the block it enters. The tracked stack is as
        // deep as the validated one at each instruction (ByRefBlockPlanner), so the operands are there.
        if (BranchOperands(instruction.Operation) is { } operands)
        {
            held.RemoveRange(held.Count - operands, operands);
            return;
        }
        if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
        {
            // An instruction this does not follow ends what the tracked stack can say.
            held.Clear();
            return;
        }
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                held.Add(_loads.Read((instruction.Operation == CilOperation.LoadArgument, Index(instruction)), pushed, state, facts));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                _stores.Record((instruction.Operation == CilOperation.StoreArgument, Index(instruction)), stack[^1], block, state, facts, evidence);
                return;
            case CilOperation.Duplicate:
                held.Add(held[^1]);
                return;
        }
        var result = _origins.Read(instruction, held, facts) with { Value = pushes == 1 ? _values.Read(instruction, stack, held) : null };
        held.RemoveRange(held.Count - pops, pops);
        for (var push = 0; push < pushes; push++) held.Add(result);
    }

    private static int Index(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    private static int? BranchOperands(CilOperation operation) => operation switch
    {
        CilOperation.Branch => 0,
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => 1,
        >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned => 2,
        _ => null,
    };
}
