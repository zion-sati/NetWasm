// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// An integer constant an operand pushes: its value, its stack kind (I4, I8 or NativeInt) and the operand's first
// instruction.
internal sealed record IntegerConstant(long Value, CliValueKind Kind, int First);

internal interface IIntegerConstantReader
{
    // The integer constant the operand ending at instructions[last] pushes; null when it is no such constant. Whether
    // the operand lies where the caller needs it, such as wholly in one block, is the caller's to check from First.
    IntegerConstant? Read(ImmutableArray<CilInstruction> instructions, int last);
}

// An ldc.i4 or ldc.i8, or an ldc.i4 a conversion widens, as C# writes a long's or a native int's small constant
// (`ldc.i4.s 10; conv.i8`): conv.i8 and conv.i keep its value, conv.u8 zero-extends it, and conv.u counts only when the
// value is not negative, since zero-extending to a native width depends on the target's. ConstantOperandReader answers
// another question: the scalar a call argument's producers push, for evaluating a call on constants.
internal sealed class IntegerConstantReader : IIntegerConstantReader
{
    public IntegerConstant? Read(ImmutableArray<CilInstruction> instructions, int last)
    {
        switch (instructions[last])
        {
            case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } }:
                return new(value, CliValueKind.I4, last);
            case { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: var value } }:
                return new(value, CliValueKind.I8, last);
        }
        if (last < 1 || instructions[last - 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var narrow } })
        {
            return null;
        }
        return instructions[last].Operation switch
        {
            CilOperation.ConvertInt64 => new(narrow, CliValueKind.I8, last - 1),
            CilOperation.ConvertInt64Unsigned => new((uint)narrow, CliValueKind.I8, last - 1),
            CilOperation.ConvertNativeInt => new(narrow, CliValueKind.NativeInt, last - 1),
            CilOperation.ConvertNativeUInt when narrow >= 0 => new(narrow, CliValueKind.NativeInt, last - 1),
            _ => null,
        };
    }
}
