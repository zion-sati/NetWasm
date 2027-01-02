// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// Follows a body from its start: over nops, and past each switch test to where the decided branch goes on. It is the path
// that runs, so what it passes over, a protected block included, does not matter. Each step goes forward.
internal sealed class SwitchDecidedEntryFinder(IDecidedBranchFinder decided) : ISwitchDecidedEntryFinder
{
    private readonly IDecidedBranchFinder _decided = decided ?? throw new ArgumentNullException(nameof(decided));

    public int? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices[instructions[index].Offset] = index;
        }

        var position = 0;
        while (position < instructions.Length)
        {
            if (instructions[position].Operation == CilOperation.Nop)
            {
                position++;
            }
            else if (_decided.Find(instructions, indices, position) is { } next)
            {
                position = next;
            }
            else
            {
                return position;
            }
        }
        return null;
    }
}
