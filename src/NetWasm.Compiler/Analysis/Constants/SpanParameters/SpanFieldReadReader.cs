// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.SpanParameters;

internal sealed class SpanFieldReadReader : ISpanFieldReadReader
{
    public SpanFieldReads Read(ImmutableArray<CilInstruction> instructions, int position)
    {
        var next = new InstructionSequence(instructions).Next(position);
        if (FieldLoad(instructions, next) is { } field)
        {
            return field == SpanTypes.LengthField ? new(next, position, OnlyReads: true) : new(null, null, OnlyReads: true);
        }
        return ScalarizedLength(instructions, position);
    }

    // The _length load of the scalarized copy, or no read for any other shape. The other load takes the address the ldarga
    // pushed where the dup's goes to _length.
    private static SpanFieldReads ScalarizedLength(ImmutableArray<CilInstruction> instructions, int position)
    {
        var sequence = new InstructionSequence(instructions);
        var duplicate = sequence.Next(position);
        var firstLoad = sequence.Next(duplicate);
        var store = sequence.Next(firstLoad);
        var secondLoad = sequence.Next(store);
        if (secondLoad >= instructions.Length || instructions[duplicate].Operation != CilOperation.Duplicate ||
            FieldLoad(instructions, firstLoad) is not { } first || instructions[store].Operation != CilOperation.StoreLocal ||
            FieldLoad(instructions, secondLoad) is not { } second)
            return default;
        return second == SpanTypes.LengthField ? new(secondLoad, duplicate, OnlyReads: true)
            : first == SpanTypes.LengthField ? new(firstLoad, duplicate, OnlyReads: true) : default;
    }

    // The name of the span field the ldfld at position loads, or null.
    private static string? FieldLoad(ImmutableArray<CilInstruction> instructions, int position) =>
        position < instructions.Length &&
        instructions[position] is
        {
            Operation: CilOperation.LoadField,
            Operand: CilOperand.FieldInstance { Value: var field },
        } && SpanTypes.IsSpan(field.DeclaringType)
            ? field.Definition.Name
            : null;
}
