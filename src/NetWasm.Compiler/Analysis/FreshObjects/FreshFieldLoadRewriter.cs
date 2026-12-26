// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// An object a method made is read back: what its constructor or a later store left in a field, which nothing else can have
// changed, is the value itself. The object is not null, so a read of it does nothing else.
internal sealed class FreshFieldLoadRewriter(IFreshFieldLoadFinder loads) : IMethodRewriteRule
{
    private readonly IFreshFieldLoadFinder _loads = loads ?? throw new ArgumentNullException(nameof(loads));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject) ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadField))
        {
            return body;
        }
        var loads = _loads.Find(body);
        if (loads.Count == 0) return body;
        var replacements = body.Instructions.Select(static original => new List<CilInstruction> { original }).ToArray();
        var changed = false;
        for (var index = 0; index < replacements.Length; index++)
        {
            var read = body.Instructions[index];
            if (!loads.TryGetValue(read.Offset, out var load) || CilPrefixes.FirstOf(body.Instructions, index) != index) continue;
            replacements[index] =
            [
                read with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                read with { Operation = load.Operation, Operand = load.Operand },
            ];
            changed = true;
        }
        return changed ? RenumberedInstructions.Splice(body, replacements) : body;
    }
}
