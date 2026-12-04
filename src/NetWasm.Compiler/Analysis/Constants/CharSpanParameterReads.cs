// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The reads through a character span parameter's address that leave the parameter as its caller passed it: its Length
// or IsEmpty property, one field load, or the field loads scalar replacement writes for an inlined callee's copy
// (ldarga; dup; ldfld; stloc; ldfld). The constant argument reduction answers the length of a span every caller passes
// empty at these reads.
internal static class CharSpanParameterReads
{
    internal const string ReadOnlyCharSpan = "[NetWasm.CoreLib]System.ReadOnlySpan`1<primitive:char>";
    internal const string CharSpan = "[NetWasm.CoreLib]System.Span`1<primitive:char>";
    private const string LengthField = "_length";

    // Whether the ldarga at position is followed only by reads of the span it addresses.
    internal static bool ReadsOnly(ImmutableArray<CilInstruction> instructions, int position, ICalledMethodResolver calls) =>
        LengthProperty(instructions, position, calls) is not null ||
        FieldLoad(instructions, Next(instructions, position)) is not null ||
        ScalarizedLength(instructions, position) is not null;

    // The span property (get_Length or get_IsEmpty) the call after the ldarga at position reads, or null. Something
    // after the ldarga takes the address it pushes, so the method has an instruction there.
    internal static string? LengthProperty(ImmutableArray<CilInstruction> instructions, int position, ICalledMethodResolver calls) =>
        Next(instructions, position) is var call && instructions[call].Operation == CilOperation.Call &&
        calls.Resolve(instructions[call]) is
        {
            DeclaringType.CanonicalName: ReadOnlyCharSpan or CharSpan,
            Definition.Name: "get_Length" or "get_IsEmpty",
        } read
            ? read.Definition.Name
            : null;

    // The position of the _length load the ldarga at position feeds: directly after it, or after the scalarized copy of
    // its other field (dup; ldfld; stloc). Null for any other shape.
    internal static int? LengthLoad(ImmutableArray<CilInstruction> instructions, int position)
    {
        var next = Next(instructions, position);
        if (FieldLoad(instructions, next) == LengthField) return next;
        return ScalarizedLength(instructions, position);
    }

    private static int? ScalarizedLength(ImmutableArray<CilInstruction> instructions, int position)
    {
        var duplicate = Next(instructions, position);
        var firstLoad = Next(instructions, duplicate);
        var store = Next(instructions, firstLoad);
        var secondLoad = Next(instructions, store);
        if (secondLoad >= instructions.Length || instructions[duplicate].Operation != CilOperation.Duplicate ||
            FieldLoad(instructions, firstLoad) is not { } first || instructions[store].Operation != CilOperation.StoreLocal ||
            FieldLoad(instructions, secondLoad) is not { } second)
            return null;
        return second == LengthField ? secondLoad : first == LengthField ? firstLoad : null;
    }

    // The position of the first instruction after position other than a nop.
    private static int Next(ImmutableArray<CilInstruction> instructions, int position)
    {
        var next = position + 1;
        while (next < instructions.Length && instructions[next].Operation == CilOperation.Nop) next++;
        return next;
    }

    // The name of the character span field the ldfld at position loads, or null.
    private static string? FieldLoad(ImmutableArray<CilInstruction> instructions, int position) =>
        position < instructions.Length &&
        instructions[position] is
        {
            Operation: CilOperation.LoadField,
            Operand: CilOperand.FieldInstance { Value: { DeclaringType.CanonicalName: ReadOnlyCharSpan or CharSpan } field },
        }
            ? field.Definition.Name
            : null;
}
