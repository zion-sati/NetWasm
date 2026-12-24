// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

internal sealed class QuotientReuseWriter : IQuotientReuseWriter
{
    public CilMethodBody Write(CilMethodBody body, QuotientCandidates candidates, IReadOnlyCollection<int> reused)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(reused);
        var instructions = body.Instructions;
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var quotients = new Dictionary<QuotientKey, int>();
        foreach (var key in reused.Select(index => candidates.Remainders[index]).Distinct())
        {
            var kind = candidates.Divisions.Values.First(division => division.Key == key).Kind;
            locals.Add(kind);
            localTypes.Add(CliTypeIdentity.FromStackKind(kind));
            quotients[key] = locals.Count - 1;
        }
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var (index, (key, _)) in candidates.Divisions)
        {
            if (quotients.TryGetValue(key, out var local))
            {
                replacements[index] = [instructions[index], Instruction(CilOperation.StoreLocal, local), Instruction(CilOperation.LoadLocal, local)];
            }
        }
        // dividend, quotient, divisor, multiply, subtract: the quotient goes in under the divisor.
        foreach (var index in reused)
        {
            replacements[index - 1] = [Instruction(CilOperation.LoadLocal, quotients[candidates.Remainders[index]]), instructions[index - 1]];
            replacements[index] = [new(0, 1, CilOperation.Multiply, new CilOperand.None()), new(0, 1, CilOperation.Subtract, new CilOperand.None())];
        }
        return RenumberedInstructions.Splice(body, replacements) with
        {
            MaxStack = body.MaxStack + 1,
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
        };
    }

    private static CilInstruction Instruction(CilOperation operation, int local) =>
        new(0, 1, operation, new CilOperand.Index(local));
}
