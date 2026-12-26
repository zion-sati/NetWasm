// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An array's length, as ldlen reads it, is from 0 to int.MaxValue. A string's or a span's comes from a field or a call, whose
// value is whatever was stored, and has no range here.
internal sealed class ArrayLengthRanges : IDeclaredValueRanges
{
    private static readonly IntegerRange Length = new(0, int.MaxValue);

    public static readonly ArrayLengthRanges Instance = new();

    public IntegerRange? Of(CilMethodBody body, CilInstruction instruction) =>
        instruction.Operation == CilOperation.LoadArrayLength ? Length : null;
}
