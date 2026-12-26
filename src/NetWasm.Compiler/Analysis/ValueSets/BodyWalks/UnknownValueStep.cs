// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// What an instruction takes goes where the walk does not follow it, and what it gives is any value. One whose effect on the
// stack is not known leaves nothing known of it.
internal sealed class UnknownValueStep : IUnknownValueStep
{
    public void Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var (pops, pushes) = (CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is { } effect
            ? (effect.Pops, effect.Pushes)
            : (walk.Height, 0);
        for (var index = 0; index < pops; index++) walk.Take();
        for (var index = 0; index < pushes; index++) walk.Push(ValueSource.Any(instruction.Operation.ToString()));
    }
}
