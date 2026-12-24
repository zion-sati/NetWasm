// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An ordinal comparison of a string with a literal of at most 16 chars calls the core library's unrolled comparison,
// as .NET's JIT unrolls it (impUtf16StringComparison, which takes up to 16 chars where vectors are 16 bytes): string's
// == and !=, string.Equals(a, b), a.Equals(b), and string.Equals, Equals, StartsWith and EndsWith with a constant
// StringComparison.Ordinal. The literal becomes the kind of comparison, its length and its first and last chunks
// (OrdinalLiteralArguments), and the call becomes String.OrdinalLiteral0 to OrdinalLiteral16
// (OrdinalLiteralHelperResolver). Equality takes the literal on either side; StartsWith and EndsWith take it as the
// argument only. The literal is the instruction right before the call, or before the comparison constant, or, on the
// left, right before a load of an argument or a local; no branch or protected region enters what it moves past. Two
// literals, or a literal and null, stay for constant folding.
internal sealed class OrdinalLiteralComparisonRewriter(
    IOrdinalLiteralCallFormReader forms,
    IOrdinalLiteralSiteFinder sites,
    IOrdinalLiteralHelperResolver helpers,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly IOrdinalLiteralCallFormReader _forms = forms ?? throw new ArgumentNullException(nameof(forms));
    private readonly IOrdinalLiteralSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IOrdinalLiteralHelperResolver _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Proofs name instructions by offset, which the rewrite renumbers; they are made after it.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null || body.ArrayStoreProof is not null ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadString))
        {
            return body;
        }
        var instructions = body.Instructions;
        IReadOnlySet<int>? entries = null;
        List<CilInstruction>[]? replacements = null;
        for (var call = 2; call < instructions.Length; call++)
        {
            if (_forms.Read(instructions[call]) is not { } form || _sites.Find(instructions, call, form) is not var (literal, comparison, right))
            {
                continue;
            }
            entries ??= _entries.Find(body);
            if (Enumerable.Range(literal + 1, call - literal).Any(inner => entries.Contains(instructions[inner].Offset)))
            {
                continue;
            }
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            var value = ((CilOperand.UserString)instructions[literal].Operand).Value;
            var arguments = OrdinalLiteralArguments.Of(instructions[literal], comparison, value);
            // On the right the arguments take the literal's place; on the left they follow the other operand.
            List<CilInstruction> rewritten = right ? [] : arguments;
            replacements[literal] = right ? arguments : [];
            rewritten.Add(instructions[call] with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(_helpers.Resolve(OrdinalLiteralArguments.ChunkBytes(value.Length))),
            });
            if (form.Negated)
            {
                rewritten.Add(OrdinalLiteralArguments.Int32(instructions[call], 0));
                rewritten.Add(instructions[call] with { Operation = CilOperation.CompareEqual, Operand = new CilOperand.None() });
            }
            if (form.Ordinal)
            {
                replacements[call - 1] = [];
            }
            replacements[call] = rewritten;
        }
        // The literal's one value becomes at most four: the comparison, the length and the two chunks.
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with { MaxStack = checked(body.MaxStack + 3) };
    }
}
