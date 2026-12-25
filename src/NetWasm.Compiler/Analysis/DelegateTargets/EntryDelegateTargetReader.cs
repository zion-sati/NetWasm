// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// The locals a method loads its known delegates' targets into on entry, as DelegateTargetHoister leaves them: a later store
// to one is another load of the same target (IDelegateTargetLoadFinder).
internal sealed class EntryDelegateTargetReader(IDelegateTargetLoadFinder loads) : IEntryObjectSlotReader
{
    private readonly IDelegateTargetLoadFinder _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public ImmutableHashSet<(bool IsArgument, int Index)> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var next = 0;
        return
        [
            .. _loads.Find(body).TakeWhile(load =>
            {
                var starts = body.Instructions[next..load.Start].All(CopiesToLocal);
                next = load.End + 1;
                return starts;
            }).Select(static load => (false, load.Local)),
        ];
    }

    // One of the instructions that copy constants and slots to locals, as the rules for loops and known arguments put ahead of
    // the rest: none can throw, branch or run code.
    private static bool CopiesToLocal(CilInstruction instruction) => instruction.Operation is CilOperation.Nop or CilOperation.StoreLocal or
        CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
        CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull;
}
