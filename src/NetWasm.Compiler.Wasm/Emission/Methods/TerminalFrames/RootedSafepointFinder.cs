// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class RootedSafepointFinder : IRootedSafepointFinder
{
    public RootedSafepoints? Find(StructuredMethod method, MethodRootMap roots, IReadOnlySet<StructuredBlockId> blocks)
    {
        var blockOf = new Dictionary<int, StructuredBlockId>();
        foreach (var id in blocks)
        {
            foreach (var offset in Offsets(method.Blocks[id]))
            {
                blockOf[offset] = id;
            }
        }
        var rooted = roots.Safepoints.Values
            .Where(point => !point.Roots.IsEmpty || !point.ConstructorCallRoots.IsEmpty)
            .ToArray();
        var rootedBlocks = new HashSet<StructuredBlockId>();
        foreach (var point in rooted)
        {
            if (!blockOf.TryGetValue(point.IlOffset, out var id))
            {
                return null;
            }
            rootedBlocks.Add(id);
        }

        return new(rooted, blockOf, rootedBlocks);
    }

    // The IL offsets a block's instructions and exit carry, which safepoints are keyed by.
    private static IEnumerable<int> Offsets(StructuredBlockDefinition block)
    {
        foreach (var instruction in block.Instructions)
        {
            yield return instruction.Offset;
        }
        switch (block.Exit)
        {
            case StructuredTerminalExit terminal:
                yield return terminal.Instruction.Offset;
                break;
            case StructuredConditionalExit conditional:
                yield return conditional.Condition.InstructionOffset;
                break;
        }
    }
}
