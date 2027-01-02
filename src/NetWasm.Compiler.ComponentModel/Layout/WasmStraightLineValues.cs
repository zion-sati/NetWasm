// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Layout;

/// <summary>
/// Numbers the integer values one function body computes, in the order of its code: two values with one number are
/// equal. Sums and differences with constants are followed, so (i + 1) - 1 is i, and commuting two operands changes no
/// number. A local holds its number until it is set or control can arrive from elsewhere.
/// </summary>
internal sealed class WasmStraightLineValues
{
    private const byte I32Add = 0x6A;
    private const byte I32Sub = 0x6B;
    private const byte I32ShiftRightUnsigned = 0x76;
    private const byte I64Add = 0x7C;
    private const byte I64Sub = 0x7D;
    private const byte I64ShiftRightUnsigned = 0x88;
    private const byte I32WrapI64 = 0xA7;
    private const byte I64ExtendI32Signed = 0xAC;
    private const byte I64ExtendI32Unsigned = 0xAD;

    // The roots of the constants of each width: a constant is its root plus itself.
    private const int I32Zero = 0;
    private const int I64Zero = 1;

    // Each number as another plus a constant; a value that is no such sum is its own root.
    private readonly List<(int Root, long Offset)> _sums = [(I32Zero, 0), (I64Zero, 0)];
    private readonly Dictionary<(int Root, long Offset), int> _numbers = [];
    private readonly Dictionary<(byte Opcode, int First, int Second), int> _operations = [];
    private readonly Dictionary<long, (int Epoch, int Number)> _locals = [];
    private int _epoch;

    // A value nothing is known of.
    public int Unknown()
    {
        _sums.Add((_sums.Count, 0));
        return _sums.Count - 1;
    }

    // The number's value as another number's, its root, plus a constant.
    public (int Root, long Constant) SumOf(int number) => _sums[number];

    // The number's value as an address, when it is a constant.
    public ulong? AddressOf(int number) => _sums[number] switch
    {
        (I32Zero, var value) => (uint)value,
        (I64Zero, var value) => (ulong)value,
        _ => null,
    };

    public int Constant(int value) => Sum(I32Zero, value);

    public int Constant(long value) => Sum(I64Zero, value);

    public int Get(long local)
    {
        if (_locals.TryGetValue(local, out var held) && held.Epoch == _epoch) return held.Number;
        var number = Unknown();
        Set(local, number);
        return number;
    }

    public void Set(long local, int number) => _locals[local] = (_epoch, number);

    // Control can arrive here from more than one place: no local's value is known.
    public void Join() => _epoch++;

    public int Unary(byte opcode, int operand) =>
        opcode is I32WrapI64 or I64ExtendI32Signed or I64ExtendI32Unsigned ? Operation(opcode, operand, -1) : Unknown();

    public int Binary(byte opcode, int first, int second)
    {
        if (opcode is not (>= I32Add and <= I32ShiftRightUnsigned or >= I64Add and <= I64ShiftRightUnsigned)) return Unknown();
        var (left, right) = (_sums[first], _sums[second]);
        var narrow = opcode < I64Add;
        var zero = narrow ? I32Zero : I64Zero;
        if (opcode is I32Add or I64Add)
        {
            if (right.Root == zero) return Sum(left.Root, Wrap(left.Offset + right.Offset, narrow));
            if (left.Root == zero) return Sum(right.Root, Wrap(left.Offset + right.Offset, narrow));
        }
        else if (opcode is I32Sub or I64Sub && right.Root == zero)
        {
            return Sum(left.Root, Wrap(left.Offset - right.Offset, narrow));
        }
        return WasmCommutativeOperations.Contains(opcode) && first > second
            ? Operation(opcode, second, first)
            : Operation(opcode, first, second);
    }

    private static long Wrap(long value, bool narrow) => narrow ? (int)value : value;

    private int Operation(byte opcode, int first, int second)
    {
        if (!_operations.TryGetValue((opcode, first, second), out var number))
        {
            _operations.Add((opcode, first, second), number = Unknown());
        }
        return number;
    }

    private int Sum(int root, long offset)
    {
        if (offset == 0) return root;
        if (!_numbers.TryGetValue((root, offset), out var number))
        {
            number = _sums.Count;
            _sums.Add((root, offset));
            _numbers.Add((root, offset), number);
        }
        return number;
    }
}
