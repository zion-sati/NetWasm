// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

// Concat holds the enumerator of each sequence in one local, one after the other, which one finally disposes. An array's has
// nothing to dispose of, but object replacement takes a local whole, so it would stay in memory for the sake of a list's.
// Such an object gets a local of its own, and the finally finds null.
internal sealed class UndisposedObjectRewriter(IUndisposedObjectFinder objects) : IMethodRewriteRule
{
    private readonly IUndisposedObjectFinder _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var found = _objects.Find(body);
        if (found.IsEmpty) return body;
        var instructions = body.Instructions;
        List<CilInstruction>[] replacements = [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        for (var place = 0; place < found.Length; place++)
        {
            var own = new CilOperand.Index(body.Locals.Length + place);
            foreach (var index in found[place].Stores)
            {
                var store = instructions[index];
                replacements[index] = [store with { Operand = own }, store with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() }, store];
            }

            foreach (var load in found[place].Loads) replacements[load] = [instructions[load] with { Operand = own }];
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(found.Select(held => body.Locals[held.Local])),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(found.Select(held => body.LocalSignatureTypes[held.Local])),
        };
    }
}
