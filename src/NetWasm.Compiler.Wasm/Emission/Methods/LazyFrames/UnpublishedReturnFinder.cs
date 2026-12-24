// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

// Searches along normal successors from the entry, through no block that publishes.
internal sealed class UnpublishedReturnFinder : IUnpublishedReturnFinder
{
    public bool Find(StructuredMethod method, HashSet<StructuredBlockId> publishing)
    {
        var seen = new HashSet<StructuredBlockId>();
        var pending = new Stack<StructuredBlockId>();
        if (!publishing.Contains(method.EntryBlock) && seen.Add(method.EntryBlock)) pending.Push(method.EntryBlock);
        while (pending.TryPop(out var block))
        {
            if (method.Blocks[block].Exit is StructuredTerminalExit { Instruction.Operation: CilOperation.Return }) return true;
            foreach (var next in method.Blocks[block].Exit.GetSuccessors())
            {
                if (!publishing.Contains(next) && seen.Add(next)) pending.Push(next);
            }
        }
        return false;
    }
}
