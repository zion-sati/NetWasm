// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Any other instruction stays as it is. It takes the numbers the walk pushed for it; one that would take a value the point
// only knows, or whose effect on the stack is unknown, ends the walk.
internal sealed class KeptInstructionRunner(IStackEffectResolver effects) : IStateInstructionRunner
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        if (_effects.Resolve(instruction) is not var (pops, pushes)) return false;
        for (; pops > 0; pops--)
        {
            if (walk.Stack.Pop().OnlyKnown) return false;
        }
        walk.Kept.Add(instruction);
        for (; pushes > 0; pushes--) walk.Stack.Push(new(Number: null, FromState: false, Pushed: null));
        return true;
    }
}
