// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An ordinal comparison of a span of chars with a literal of at most 16 chars calls the core library's unrolled
// comparison, as .NET's JIT unrolls it (impSpanEqualsOrStartsWith): MemoryExtensions' SequenceEqual, StartsWith and
// EndsWith of two spans of chars, and its Equals, StartsWith and EndsWith with a constant StringComparison.Ordinal,
// where one span is a literal's, `ldstr; call MemoryExtensions.AsSpan(string)` as C# writes a span literal. The literal
// becomes the kind of comparison, its length and its first and last chunks (OrdinalLiteralArguments), and the call
// becomes MemoryExtensions.OrdinalLiteral0 to OrdinalLiteral16 (OrdinalLiteralHelperResolver). Equality takes the
// literal on either side; StartsWith and EndsWith take it as the argument only. The literal's two instructions come right
// before the call, or before the comparison constant, or, on the left, right before a load of an argument or a local; no
// branch or protected region enters what it moves past.
internal sealed class OrdinalLiteralSpanComparisonRewriter(
    ICalledMethodResolver calledMethods,
    IOrdinalLiteralHelperResolver helpers,
    INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    // The core library's OrdinalLiteralComparison values a span takes.
    private const int EqualComparison = 0;
    private const int StartsWithComparison = 2;
    private const int EndsWithComparison = 3;
    private const int Ordinal = 4;
    private const string MemoryExtensions = "System.MemoryExtensions";

    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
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
        // A comparison takes two spans, so the earliest call has two instructions before it.
        for (var call = 2; call < instructions.Length; call++)
        {
            if (Form(instructions[call]) is not { } form || Match(instructions, call, form) is not var (literal, right))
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
            var arguments = OrdinalLiteralArguments.Of(instructions[literal], form.Comparison, value);
            // On the right the arguments take the literal's place; on the left they follow the other operand.
            List<CilInstruction> rewritten = right ? [] : arguments;
            replacements[literal] = right ? arguments : [];
            replacements[literal + 1] = [];
            rewritten.Add(instructions[call] with
            {
                Operand = new CilOperand.MethodInstance(_helpers.Resolve(OrdinalLiteralArguments.ChunkBytes(value.Length))),
            });
            if (form.Ordinal)
            {
                replacements[call - 1] = [];
            }
            replacements[call] = rewritten;
        }
        // The literal's span becomes at most four values: the comparison, the length and the two chunks.
        return replacements is null
            ? body
            : RenumberedInstructions.Splice(body, replacements) with { MaxStack = checked(body.MaxStack + 3) };
    }

    // The ldstr's index and whether the literal is on the right, where the call compares a literal it can take.
    private (int Literal, bool Right)? Match(ImmutableArray<CilInstruction> instructions, int call, CallForm form)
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
        if (IsLiteralSpan(instructions, at))
        {
            return (at - 1, true);
        }
        return form.Symmetric && instructions[at].Operation is CilOperation.LoadArgument or CilOperation.LoadLocal &&
            IsLiteralSpan(instructions, at - 1)
            ? (at - 2, false)
            : null;
    }

    // Whether the instruction at the index makes a span of a literal the comparisons take: `ldstr; call AsSpan(string)`.
    private bool IsLiteralSpan(ImmutableArray<CilInstruction> instructions, int asSpan) =>
        asSpan >= 1 &&
        instructions[asSpan - 1] is
        {
            Operation: CilOperation.LoadString,
            Operand: CilOperand.UserString { Value.Length: <= OrdinalLiteralArguments.MaximumLength },
        } &&
        instructions[asSpan].Operation == CilOperation.Call &&
        _calledMethods.Resolve(instructions[asSpan]) is
        {
            DeclaringType.FullName: MemoryExtensions,
            Definition: { Name: "AsSpan", IsStatic: true },
            Signature.ParameterSignatureTypes: [{ CanonicalName: "primitive:string" }],
        };

    // What a call to MemoryExtensions' comparisons of two spans of chars takes: the comparison, whether it takes the
    // literal on the left too, and whether a StringComparison argument precedes the call.
    private CallForm? Form(CilInstruction instruction)
    {
        if (instruction.Operation != CilOperation.Call ||
            _calledMethods.Resolve(instruction) is not { DeclaringType.FullName: MemoryExtensions } method ||
            method.Signature.ReturnSignatureType.CanonicalName != "primitive:bool")
        {
            return null;
        }
        var parameters = method.Signature.ParameterSignatureTypes;
        var ordinal = parameters is [_, _, { FullName: "System.StringComparison" }];
        if (parameters.Length != (ordinal ? 3 : 2) || !parameters.Take(2).All(parameter => IsCharSpan(parameter, method.MethodArguments)))
        {
            return null;
        }
        return (method.Definition.Name, ordinal) switch
        {
            ("SequenceEqual", false) or ("Equals", true) => new(EqualComparison, true, ordinal),
            ("StartsWith", _) => new(StartsWithComparison, false, ordinal),
            ("EndsWith", _) => new(EndsWithComparison, false, ordinal),
            _ => null,
        };
    }

    // Whether the parameter is a ReadOnlySpan<char>, its element named or the method's char type argument.
    private static bool IsCharSpan(CliTypeIdentity parameter, ImmutableArray<CliTypeIdentity> methodArguments)
    {
        if (!ReadOnlySpanElements.TryGetReadOnlySpanElement(parameter, out var element))
        {
            return false;
        }
        if (element.Shape == CliTypeShape.GenericMethodParameter)
        {
            if ((uint)element.GenericParameterIndex >= (uint)methodArguments.Length)
            {
                return false;
            }
            element = methodArguments[element.GenericParameterIndex];
        }
        return element.CanonicalName == "primitive:char";
    }

    private sealed record CallForm(int Comparison, bool Symmetric, bool Ordinal);
}
