// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The locals that stay candidates and the blocks each appears in, by local (null for a local no block names).
internal sealed record BlockLocalAppearances(bool[] Candidates, List<int>?[] Blocks);

internal interface IBlockLocalAppearanceReader
{
    // The blocks each candidate appears in. A candidate a block reads before it writes it holds a value into that block
    // (the method's zeroed locals included), so it stops being a candidate.
    BlockLocalAppearances Read(CilMethodBody body, ShareableLocals locals);
}

internal sealed class BlockLocalAppearanceReader(IControlFlowGraphBuilder graphs) : IBlockLocalAppearanceReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));

    public BlockLocalAppearances Read(CilMethodBody body, ShareableLocals locals)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(locals);
        var candidates = (bool[])locals.Candidates.Clone();
        var blocks = new List<int>?[candidates.Length];
        var written = new HashSet<int>();
        foreach (var block in _graphs.Build(body).Blocks)
        {
            written.Clear();
            foreach (var instruction in block.Instructions)
            {
                if (instruction is not
                    {
                        Operation: CilOperation.LoadLocal or CilOperation.StoreLocal,
                        Operand: CilOperand.Index { Value: var local },
                    } || !candidates[local])
                {
                    continue;
                }
                if (instruction.Operation == CilOperation.LoadLocal && !written.Contains(local))
                {
                    candidates[local] = false;
                    continue;
                }
                written.Add(local);
                var appearances = blocks[local] ??= [];
                if (appearances.Count == 0 || appearances[^1] != block.Index)
                {
                    appearances.Add(block.Index);
                }
            }
        }
        return new(candidates, blocks);
    }
}
