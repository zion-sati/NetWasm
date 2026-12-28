// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.SpanLengths;

// What splitting a span local into its two fields leaves: both fields of one span, a copy of another span's two locals, an
// array's first element and its length, or nothing and 0. The code has no nops.
internal sealed class SpanStoreReader(ICalledMethodResolver calledMethods) : ISpanStoreReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));

    public SpanStore? Read(IReadOnlyList<CilInstruction> code, int store)
    {
        ArgumentNullException.ThrowIfNull(code);
        return Fields(code, store) ?? FieldsByTwoAddresses(code, store) ?? Copy(code, store) ?? SwappedCopy(code, store) ?? Array(code, store) ?? Empty(code, store);
    }

    // address; dup; ldfld _reference; stloc; ldfld _length; stloc
    private static SpanStore? Fields(IReadOnlyList<CilInstruction> code, int store) =>
        store > 2 && IsAddress(code[store - 3]) &&
        IsCode(code, store - 2, CilOperation.Duplicate, CilOperation.LoadField, CilOperation.StoreLocal, CilOperation.LoadField, CilOperation.StoreLocal)
            ? OfOneSpan(code, store, store + 1, 3)
            : null;

    // address; ldfld _reference; stloc; address; ldfld _length; stloc
    private static SpanStore? FieldsByTwoAddresses(IReadOnlyList<CilInstruction> code, int store) =>
        store > 1 && IsAddress(code[store - 2]) && IsCode(code, store - 1, CilOperation.LoadField, CilOperation.StoreLocal) &&
        IsCode(code, store + 2, CilOperation.LoadField, CilOperation.StoreLocal) && Same(code[store - 2], code[store + 1])
            ? OfOneSpan(code, store, store + 2, 2)
            : null;

    private static SpanStore? OfOneSpan(IReadOnlyList<CilInstruction> code, int store, int length, int pushes) =>
        SpanWithField(code[store - 1], "_reference") is { } span && span.Equals(SpanWithField(code[length], "_length"))
            ? new(Local(code[length + 1]), span.TypeArguments[0], null, Part(code, store - pushes, length + 1))
            : null;

    // ldloc reference; stloc; ldloc length; stloc
    private static SpanStore? Copy(IReadOnlyList<CilInstruction> code, int store) =>
        IsCode(code, store - 1, CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.LoadLocal, CilOperation.StoreLocal)
            ? new(Local(code[store + 2]), null, (Local(code[store - 1]), Local(code[store + 1])), Part(code, store - 1, store + 2))
            : null;

    // ldloc reference; ldloc length; stloc length; stloc reference
    private static SpanStore? SwappedCopy(IReadOnlyList<CilInstruction> code, int store) =>
        IsCode(code, store - 3, CilOperation.LoadLocal, CilOperation.LoadLocal, CilOperation.StoreLocal, CilOperation.StoreLocal)
            ? new(Local(code[store - 1]), null, (Local(code[store - 3]), Local(code[store - 2])), Part(code, store - 3, store))
            : null;

    // array; call GetArrayDataReference; stloc; array; ldlen; conv.i4; stloc
    private SpanStore? Array(IReadOnlyList<CilInstruction> code, int store) =>
        store > 1 && code[store - 2].Operation is CilOperation.LoadLocal or CilOperation.LoadArgument && IsCode(code, store - 1, CilOperation.Call, CilOperation.StoreLocal) &&
        IsCode(code, store + 2, CilOperation.LoadArrayLength, CilOperation.ConvertInt32, CilOperation.StoreLocal) && Same(code[store - 2], code[store + 1]) &&
        ArrayStart(code[store - 1]) is { } element
            ? new(Local(code[store + 4]), element, null, Part(code, store - 2, store + 4)) { MayThrow = true }
            : null;

    // conv.i; stloc; ldc.i4.0; stloc
    private static SpanStore? Empty(IReadOnlyList<CilInstruction> code, int store) =>
        IsCode(code, store - 1, CilOperation.ConvertNativeInt, CilOperation.StoreLocal, CilOperation.LoadInt32, CilOperation.StoreLocal) &&
        code[store + 1].Operand is CilOperand.ConstantI4 { Value: 0 }
            ? new(Local(code[store + 2]), null, null, Part(code, store - 1, store + 2))
            : null;

    private static bool IsCode(IReadOnlyList<CilInstruction> code, int first, params CilOperation[] operations) =>
        first >= 0 && code.Skip(first).Take(operations.Length).Select(static instruction => instruction.Operation).SequenceEqual(operations);

    private static bool IsAddress(CilInstruction instruction) => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress;

    private static bool Same(CilInstruction left, CilInstruction right) => left.Operation == right.Operation && left.Operand.Equals(right.Operand);

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;

    private static CilInstruction[] Part(IReadOnlyList<CilInstruction> code, int first, int last) => [.. code.Skip(first).Take(last - first + 1)];

    // The span type whose field of that name the instruction loads.
    private static CliTypeIdentity? SpanWithField(CilInstruction load, string name) =>
        load.Operand is CilOperand.FieldInstance { Value: var field } && field.Definition.Name == name &&
        field.DeclaringType.ElementType?.CoreLibFullName is "System.Span`1" or "System.ReadOnlySpan`1"
            ? field.DeclaringType
            : null;

    private CliTypeIdentity? ArrayStart(CilInstruction call) =>
        _calledMethods.Resolve(call) is { } method && method.DeclaringType.CoreLibFullName == "System.Runtime.InteropServices.MemoryMarshal" &&
        method.Definition.Name == "GetArrayDataReference" && method.MethodArguments.Length == 1
            ? method.MethodArguments[0]
            : null;
}
