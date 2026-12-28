// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class WindowCopier : IWindowCopier
{
    public void Copy(CallHoistingState state, int first, int call, List<CilInstruction> prefix)
    {
        var instructions = state.Instructions;
        var replacements = state.Replacements;
        for (var index = first; index <= call; index++)
        {
            // A run an enclosing loop moved goes as what replaced it: the load of its local.
            if (state.Claimed.Contains(index))
            {
                prefix.AddRange(replacements[index]);
            }
            else
            {
                prefix.Add(new CilInstruction(0, 1, instructions[index].Operation, instructions[index].Operand)
                {
                    SequencePointOffset = instructions[index].LineOffset,
                    CallSite = instructions[index].CallSite,
                    InlinedFrom = instructions[index].InlinedFrom,
                });
            }
            replacements[index] = [];
            state.Claimed.Add(index);
        }
    }
}
