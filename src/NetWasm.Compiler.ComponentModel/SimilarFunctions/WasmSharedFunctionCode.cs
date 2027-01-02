// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.SimilarFunctions;

// The instruction and type bytes shared functions and their copies are read and written with.
internal static class WasmSharedFunctionCode
{
    public const byte Block = 0x02;
    public const byte Loop = 0x03;
    public const byte If = 0x04;
    public const byte End = 0x0b;
    public const byte Branch = 0x0c;
    public const byte BranchIf = 0x0d;
    public const byte BranchTable = 0x0e;
    public const byte Call = 0x10;
    public const byte CallIndirect = 0x11;
    public const byte TryTable = 0x1f;
    public const byte LocalGet = 0x20;
    public const byte LocalTee = 0x22;
    public const byte I32Const = 0x41;
    public const byte I64Const = 0x42;
    public const byte F32Const = 0x43;
    public const byte F64Const = 0x44;
    public const byte I32Add = 0x6a;
    public const byte I32 = 0x7f;
    public const byte FuncReference = 0x70;
    public const byte FunctionType = 0x60;

    // The type of a constant instruction's value: i32, i64, f32 and f64 count down where the instructions count up.
    public static byte ValueType(byte constant) => (byte)(I32 - (constant - I32Const));

    // The bytes an unsigned LEB128 value takes.
    public static int Length(uint value)
    {
        var length = 1;
        while ((value >>= 7) != 0) length++;
        return length;
    }
}
