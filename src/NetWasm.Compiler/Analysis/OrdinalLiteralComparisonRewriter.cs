// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
    ICalledMethodResolver calledMethods,
    IOrdinalLiteralHelperResolver helpers) : IMethodRewriteRule
{
    // The core library's OrdinalLiteralComparison values.
    private const int EqualComparison = 0;
    private const int InstanceEqualComparison = 1;
    private const int StartsWithComparison = 2;
    private const int EndsWithComparison = 3;
    private const int Ordinal = 4;

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IOrdinalLiteralHelperResolver _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));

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
        HashSet<int>? entries = null;
        List<CilInstruction>[]? replacements = null;
        for (var call = 2; call < instructions.Length; call++)
        {
            if (Form(instructions[call]) is not { } form || Match(instructions, call, form) is not var (literal, comparison, right))
            {
                continue;
            }
            entries ??= InstructionEntries.Of(body);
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

    // The literal's index, the comparison and whether the literal is on the right, where the call compares a literal it
    // can take.
    private static (int Literal, int Comparison, bool Right)? Match(ImmutableArray<CilInstruction> instructions, int call,
        CallForm form)
    {
        var at = call - 1;
        if (form.Ordinal)
        {
            if (instructions[at] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: Ordinal } })
            {
                return null;
            }
            at--;
        }
        if (at < 1)
        {
            return null;
        }
        if (IsLiteral(instructions[at]))
        {
            return IsConstant(instructions[at - 1]) ? null : (at, form.Right, true);
        }
        return form.Left is { } left && instructions[at].Operation is CilOperation.LoadArgument or CilOperation.LoadLocal &&
            IsLiteral(instructions[at - 1])
            ? (at - 1, left, false)
            : null;
    }

    // What a call to string's comparisons takes: the comparison with the literal on the right and on the left (none
    // where the order matters), whether a StringComparison argument precedes the call, and whether the result is negated.
    private CallForm? Form(CilInstruction instruction)
    {
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            _calledMethods.Resolve(instruction) is not { DeclaringType.CanonicalName: "primitive:string" } method)
        {
            return null;
        }
        var definition = method.Definition;
        var parameters = definition.Signature.ParameterSignatureTypes;
        if (parameters.IsEmpty || definition.Signature.ReturnSignatureType.CanonicalName != "primitive:bool")
        {
            return null;
        }
        var ordinal = parameters[^1].FullName == "System.StringComparison";
        var strings = parameters.Length - (ordinal ? 1 : 0);
        if (strings + (definition.IsStatic ? 0 : 1) != 2 ||
            parameters.Take(strings).Any(static parameter => parameter.CanonicalName != "primitive:string"))
        {
            return null;
        }
        return (definition.Name, definition.IsStatic) switch
        {
            ("op_Equality", true) => new(EqualComparison, EqualComparison, false, false),
            ("op_Inequality", true) => new(EqualComparison, EqualComparison, false, true),
            ("Equals", true) => new(EqualComparison, EqualComparison, ordinal, false),
            ("Equals", false) => new(InstanceEqualComparison, EqualComparison, ordinal, false),
            ("StartsWith", false) when ordinal => new(StartsWithComparison, null, true, false),
            ("EndsWith", false) when ordinal => new(EndsWithComparison, null, true, false),
            _ => null,
        };
    }

    private static bool IsLiteral(CilInstruction instruction) =>
        instruction is
        {
            Operation: CilOperation.LoadString,
            Operand: CilOperand.UserString { Value.Length: <= OrdinalLiteralArguments.MaximumLength },
        };

    private static bool IsConstant(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadString or CilOperation.LoadNull;

    private sealed record CallForm(int Right, int? Left, bool Ordinal, bool Negated);
}
