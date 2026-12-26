// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitNumberPlacer : IUnitNumberPlacer
{
    private const byte I32Constant = 0x41;
    private const byte I64Constant = 0x42;

    public ImmutableArray<UnitNumberPlace> Place(byte[] body, EmittedNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(numbers);
        if (numbers.Numbers.IsEmpty) return [];
        var places = ImmutableArray.CreateBuilder<UnitNumberPlace>(numbers.Numbers.Length);
        var indices = ImmutableArray.CreateBuilder<WasmIndexOperand>();
        var constants = 0;
        for (var position = WasmBodyReader.AtCode(body).Position; position < body.Length;)
        {
            var next = WasmInstructionDecoder.Next(body, position, indices);
            indices.Clear();
            if (body[position] is I32Constant or I64Constant)
            {
                if (places.Count < numbers.Numbers.Length && numbers.Numbers[places.Count] is var number && number.Ordinal == constants)
                {
                    var reader = new WasmBodyReader(body);
                    reader.Seek(position + 1);
                    if (reader.Signed() != number.Constant.Value) throw Misplaced($"constant {constants} is not {number.Constant}");
                    places.Add(new(position + 1, next - position - 1, number.Constant));
                }
                constants++;
            }
            position = next;
        }
        return constants == numbers.Constants
            ? places.MoveToImmutable()
            : throw Misplaced($"it has {constants} integer constants, but emission recorded {numbers.Constants}");
    }

    private static InvalidOperationException Misplaced(string why) => new(
        $"The program's numbers in a function's body cannot be placed: {why}. A constant was written as bytes, or out of order.");
}
