// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Object replacement follows an object through locals, not to a place where paths meet with one each on the stack: a
// query's Take gives either the iterator it was called on or a new one of its class. Each path stores its object to one
// local instead, which the place they meet at loads.
internal sealed class MetObjectLocalRewriter(IMetObjectFinder objects) : IMethodRewriteRule
{
    private readonly IMetObjectFinder _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var met = _objects.Find(body);
        if (met.IsEmpty) return body;
        var instructions = body.Instructions;
        List<CilInstruction>[] replacements = [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
        for (var place = 0; place < met.Length; place++)
        {
            var local = new CilOperand.Index(body.Locals.Length + place);
            foreach (var load in met[place].Loads)
            {
                replacements[load].Add(instructions[load] with { Operation = CilOperation.StoreLocal, Operand = local });
            }

            var join = met[place].Join;
            replacements[join].Insert(0, instructions[join] with { Operation = CilOperation.LoadLocal, Operand = local });
        }

        return RenumberedInstructions.Splice(body, replacements) with
        {
            Locals = body.Locals.AddRange(met.Select(static _ => CliValueKind.ManagedReference)),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(met.Select(static place => place.Type)),
        };
    }
}
