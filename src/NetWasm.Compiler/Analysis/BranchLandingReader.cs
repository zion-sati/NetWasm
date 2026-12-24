// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Reads the branches that land on each instruction of a body: a branch whose target is not an instruction lands nowhere.
internal sealed class BranchLandingReader : IBranchLandingReader
{
    public BranchLandings Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices)
    {
        var landings = new Dictionary<int, ImmutableArray<int>.Builder>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } && indices.TryGetValue(target, out var landing))
            {
                if (!landings.TryGetValue(landing, out var branches))
                {
                    landings[landing] = branches = ImmutableArray.CreateBuilder<int>();
                }
                branches.Add(index);
            }
        }
        var byLanding = new Dictionary<int, ImmutableArray<int>>(landings.Count);
        foreach (var (landing, branches) in landings)
        {
            byLanding[landing] = branches.ToImmutable();
        }
        return new BranchLandings(byLanding);
    }
}
