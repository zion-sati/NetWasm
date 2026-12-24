// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The locals that may share slots, and every local's type: a local is one of a type by its stack kind and its signature
// type, so a bool and an int are two though both are i4 on the stack.
internal sealed record ShareableLocals(bool[] Candidates, (CliValueKind Kind, CliTypeIdentity Type)[] Types);

internal interface IShareableLocalFinder
{
    // The locals that may share: neither pinned, address-taken nor read by a protected block's entry. Null when no two
    // of them are of one type, since then nothing can share.
    ShareableLocals? Find(CilMethodBody body);
}

internal sealed class ShareableLocalFinder : IShareableLocalFinder
{
    public ShareableLocals? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var candidates = new bool[body.Locals.Length];
        Array.Fill(candidates, true);
        foreach (var local in body.PinnedLocals)
        {
            candidates[local] = false;
        }
        foreach (var region in body.ExceptionRegions)
        {
            if (region.PassThroughLocal is { } local) candidates[local] = false;
        }
        foreach (var instruction in body.Instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } })
            {
                candidates[local] = false;
            }
        }
        var types = new (CliValueKind, CliTypeIdentity)[candidates.Length];
        var seen = new HashSet<(CliValueKind, CliTypeIdentity)>();
        var shared = false;
        for (var local = 0; local < candidates.Length; local++)
        {
            types[local] = (body.Locals[local], body.LocalSignatureTypes[local]);
            if (candidates[local] && !seen.Add(types[local])) shared = true;
        }
        return shared ? new(candidates, types) : null;
    }
}
