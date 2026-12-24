// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class ReentryLeaveBuilder : IReentryLeaveBuilder
{
    public ImmutableArray<LoweredInstruction> Build(TryReentry reentry, TryEntryPlan plan, TryEntryPlacement placement) =>
    [
        new(CilOperation.LoadInt32, new CilOperand.ConstantI4(Array.IndexOf(plan.Targets[reentry.Try], reentry.Target) + 1)),
        new(CilOperation.StoreLocal, new CilOperand.Index(plan.Locals[reentry.Try])),
        new(CilOperation.Leave, new CilOperand.BranchTarget(placement.Entries[reentry.Try])),
    ];
}
