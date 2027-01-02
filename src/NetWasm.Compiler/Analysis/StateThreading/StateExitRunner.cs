// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// An instruction that ends the method, the handler or the filter stays, with the value it takes. Whatever is under that
// value goes with the stack.
internal sealed class StateExitRunner : IStateInstructionRunner
{
    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(instruction);
        bool takes;
        switch (instruction.Operation)
        {
            // A return takes the method's result, the only value there can be.
            case CilOperation.Return:
                takes = walk.Stack.Count > 0;
                break;
            case CilOperation.Throw or CilOperation.EndFilter:
                takes = true;
                break;
            case CilOperation.Rethrow or CilOperation.EndFinally:
                takes = false;
                break;
            default:
                return null;
        }
        if (takes && walk.Stack.Pop().OnlyKnown) return false;
        walk.Kept.Add(instruction);
        walk.Stack.Clear();
        return true;
    }
}
