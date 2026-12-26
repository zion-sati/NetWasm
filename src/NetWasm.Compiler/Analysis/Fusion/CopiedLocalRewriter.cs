// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A local that only passes on what another local holds is read as that other local, and the copies go. An object's fields
// are such locals once it is replaced: an iterator's current value is copied out of the local that made it, and then again
// into the loop's variable.
internal sealed class CopiedLocalRewriter(ICopiedLocalFinder copies) : IMethodRewriteRule
{
    private readonly ICopiedLocalFinder _copies = copies ?? throw new ArgumentNullException(nameof(copies));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (_copies.Find(body) is not { } copied) return body;
        var replacements = body.Instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (load, source) in copied.Loads)
        {
            replacements[load] = [body.Instructions[load] with { Operand = new CilOperand.Index(source) }];
        }
        foreach (var store in copied.Stores)
        {
            replacements[store - 1] = [];
            replacements[store] = [];
        }
        return RenumberedInstructions.Splice(body, replacements);
    }
}
