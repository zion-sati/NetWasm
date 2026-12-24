// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExactArrayStores;

public sealed class ExactSlotTransfer(IExactArrayPushProver pushes) : IExactSlotTransfer
{
    private readonly IExactArrayPushProver _pushes = pushes ?? throw new ArgumentNullException(nameof(pushes));

    public void Transfer(
        CilInstruction instruction,
        List<bool> exact,
        int after,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType,
        Dictionary<CliTypeIdentity, bool> sealedClasses)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(exact);
        ArgumentNullException.ThrowIfNull(argumentType);
        ArgumentNullException.ThrowIfNull(sealedClasses);
        if (instruction.Operation == CilOperation.Duplicate && exact.Count != 0)
        {
            exact.Add(exact[^1]);
            return;
        }
        // An instruction leaves the slots below what it pops untouched: an
        // array initializer's stelem.ref leaves the array its dup copied. One
        // whose stack effect is not known (a call) pushes at most one value, so
        // the slots below the next stack's top are ones it left untouched.
        var kept = CilStackEffects.Of(instruction) is { } effect && effect.Pops <= exact.Count &&
            exact.Count - effect.Pops + effect.Pushes == after
                ? exact.Count - effect.Pops
                : Math.Min(exact.Count, Math.Max(after - 1, 0));
        exact.RemoveRange(kept, exact.Count - kept);
        while (exact.Count < after)
        {
            exact.Add(false);
        }
        if (exact.Count != 0 && _pushes.Prove(instruction, localSignatureTypes, argumentType, sealedClasses))
        {
            exact[^1] = true;
        }
    }
}
