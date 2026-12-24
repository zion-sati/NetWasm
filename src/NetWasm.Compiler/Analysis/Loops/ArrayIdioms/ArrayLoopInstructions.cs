// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

// What the instructions of a counted loop over an array are, and the instructions a rewrite writes for them.
internal static class ArrayLoopInstructions
{
    public static bool IsCounter(CilInstruction instruction, int counter) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } && local == counter;

    public static bool IsArray(CilInstruction instruction, int counter) =>
        instruction.Operation == CilOperation.LoadArgument ||
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } && local != counter;

    // A constant of the element's own stack type, or a local or argument.
    public static bool IsValue(CilInstruction instruction, int counter, CliTypeIdentity element) =>
        (instruction.Operation, element.StackKind) is
            (CilOperation.LoadInt32, CliValueKind.I4) or (CilOperation.LoadInt64, CliValueKind.I8) or
            (CilOperation.LoadFloat32, CliValueKind.F4) or (CilOperation.LoadFloat64, CliValueKind.F8) ||
        IsArray(instruction, counter);

    public static bool IsPrimitive(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.Primitive or CliTypeShape.Named && type.IsValueType &&
        type.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt;

    public static CilInstruction Copy(CilInstruction instruction) =>
        new(0, 1, instruction.Operation, instruction.Operand);

    public static CilInstruction Call(MethodInstanceModel method) =>
        new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method));
}
