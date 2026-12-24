// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class StraightTailDecider : IStraightTailDecider
{
    // A tail the arms can each carry: straight-line blocks in order, each entered with an empty
    // stack and flowing or jumping into the next, the last returning or throwing. The tail holds
    // at least the region after the leading if.
    public bool Decide(StructuredMethod method, ImmutableArray<StructuredRegion> tail)
    {
        if (!tail.All(region => region is StructuredCode code && method.Blocks[code.Occurrence.Block].EntryStack.IsEmpty))
        {
            return false;
        }
        var blocks = tail.Select(static region => ((StructuredCode)region).Occurrence.Block).ToArray();
        for (var index = 0; index + 1 < blocks.Length; index++)
        {
            var target = method.Blocks[blocks[index]].Exit switch
            {
                StructuredFallthroughExit flow => flow.Target,
                StructuredBranchExit jump => jump.Target,
                _ => (StructuredBlockId?)null,
            };
            if (target != blocks[index + 1]) return false;
        }
        return method.Blocks[blocks[^1]].Exit is StructuredTerminalExit
        { Instruction.Operation: CilOperation.Return or CilOperation.Throw };
    }
}
