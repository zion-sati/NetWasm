// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Tables over the kinds of stack values.
internal static class StackKindTables
{
    internal static bool Holds(this StackKinds kinds, CliValueKind value) => ((int)kinds >> (int)value & 1) != 0;

    // ECMA-335 Table III.2's numbers: equal kinds, an int32 with a native int (native int), and a float with a float,
    // float32 and float64 both F (float64 where they differ).
    internal static CliValueKind? Combine(CliValueKind left, CliValueKind right) => (left, right) switch
    {
        _ when left == right => left,
        (CliValueKind.NativeInt, CliValueKind.I4) or (CliValueKind.I4, CliValueKind.NativeInt) => CliValueKind.NativeInt,
        (CliValueKind.F4, CliValueKind.F8) or (CliValueKind.F8, CliValueKind.F4) => CliValueKind.F8,
        _ => null,
    };
}
