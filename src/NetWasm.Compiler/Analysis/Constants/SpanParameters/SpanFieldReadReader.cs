// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

internal sealed class SpanFieldReadReader : ISpanFieldReadReader
{
    private const string LengthField = "_length";

    public SpanFieldReads Read(ImmutableArray<CilInstruction> instructions, int position)
    {
        var next = new InstructionSequence(instructions).Next(position);
        if (FieldLoad(instructions, next) is { } field) return new(field == LengthField ? next : null, OnlyReads: true);
        var length = ScalarizedLength(instructions, position);
        return new(length, OnlyReads: length is not null);
    }

    // The position of the _length load of the scalarized copy, or null for any other shape.
    private static int? ScalarizedLength(ImmutableArray<CilInstruction> instructions, int position)
    {
        var sequence = new InstructionSequence(instructions);
        var duplicate = sequence.Next(position);
        var firstLoad = sequence.Next(duplicate);
        var store = sequence.Next(firstLoad);
        var secondLoad = sequence.Next(store);
        if (secondLoad >= instructions.Length || instructions[duplicate].Operation != CilOperation.Duplicate ||
            FieldLoad(instructions, firstLoad) is not { } first || instructions[store].Operation != CilOperation.StoreLocal ||
            FieldLoad(instructions, secondLoad) is not { } second)
            return null;
        return second == LengthField ? secondLoad : first == LengthField ? firstLoad : null;
    }

    // The name of the character span field the ldfld at position loads, or null.
    private static string? FieldLoad(ImmutableArray<CilInstruction> instructions, int position) =>
        position < instructions.Length &&
        instructions[position] is
        {
            Operation: CilOperation.LoadField,
            Operand: CilOperand.FieldInstance { Value: { DeclaringType.CanonicalName: CharSpanTypes.ReadOnlyCharSpan or CharSpanTypes.CharSpan } field },
        }
            ? field.Definition.Name
            : null;
}
