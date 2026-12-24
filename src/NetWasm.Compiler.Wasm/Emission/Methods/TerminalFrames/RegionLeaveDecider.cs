// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class RegionLeaveDecider : IRegionLeaveDecider
{
    // Whether every path through the arm returns or throws: its last region does. The regions every path must leave
    // through wait in a heap stack, as deep as an else-if chain.
    public bool Decide(StructuredMethod method, StructuredRegion arm)
    {
        var pending = new Stack<StructuredRegion>();
        pending.Push(arm);
        while (pending.TryPop(out var region))
        {
            switch (region)
            {
                case StructuredCode code when method.Blocks[code.Occurrence.Block].Exit is StructuredTerminalExit
                {
                    Instruction.Operation: CilOperation.Return or CilOperation.Throw,
                }:
                    break;
                case StructuredSequence { Regions.Length: not 0 } sequence:
                    pending.Push(sequence.Regions[^1]);
                    break;
                case StructuredIf branch:
                    pending.Push(branch.WhenFalse);
                    pending.Push(branch.WhenTrue);
                    break;
                default:
                    return false;
            }
        }

        return true;
    }
}
