// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.SpanLengths;

// The code that stores a span's reference in one local and its length in another.
internal static class SpanLengthFixtures
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);

    public static readonly CliTypeIdentity U4 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);

    public static CliTypeIdentity Span(CliTypeIdentity element, string name = "ReadOnlySpan`1", AssemblyIdentity? assembly = null) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(assembly ?? CoreLib, "System", name, isValueType: true), [element]);

    public static CilInstruction Field(CliTypeIdentity type, string name) => new(0, 0, CilOperation.LoadField, new CilOperand.FieldInstance(
        new FieldInstanceModel(new(new(CoreLib, 0x04000001), new(CoreLib, 0x02000001), name, CliValueKind.I4, false), type, I4)));

    public static CilInstruction LocalAddress(int local) => new(0, 0, CilOperation.LoadLocalAddress, new CilOperand.Index(local));

    public static CilInstruction ArgumentAddress(int argument) => new(0, 0, CilOperation.LoadArgumentAddress, new CilOperand.Index(argument));

    // Both fields of the span at the address, which is pushed once.
    public static CilInstruction[] FieldsOf(CilInstruction address, CliTypeIdentity span, int reference, int length) =>
        [address, I(CilOperation.Duplicate), Field(span, "_reference"), Store(reference), Field(span, "_length"), Store(length)];

    // The same with the address pushed for each.
    public static CilInstruction[] FieldsOfEach(CilInstruction address, CliTypeIdentity span, int reference, int length) =>
        [address, Field(span, "_reference"), Store(reference), address, Field(span, "_length"), Store(length)];

    public static CilInstruction[] CopyOf(int fromReference, int fromLength, int reference, int length) =>
        [Local(fromReference), Store(reference), Local(fromLength), Store(length)];

    // Both pushed first, and the length stored first.
    public static CilInstruction[] SwappedCopyOf(int fromReference, int fromLength, int reference, int length) =>
        [Local(fromReference), Local(fromLength), Store(length), Store(reference)];

    public static CilInstruction[] OfArray(CilInstruction array, CliTypeIdentity element, int reference, int length) =>
        [array, ArrayStart(element), Store(reference), array, I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32), Store(length)];

    // A list's array and its size, which is no more than the array holds; the code stands behind `before` others.
    public static CilInstruction[] OfList(CilInstruction list, CliTypeIdentity element, int reference, int length, int array, int before = 0) =>
        [Store(length), list, Field(Span(element), "_items"), Store(array), Local(length), Local(array), I(CilOperation.LoadArrayLength), I(CilOperation.ConvertInt32),
            To(CilOperation.BranchIfLessThanOrEqualUnsigned, before + 12), I(CilOperation.Call), I(CilOperation.LoadNull), I(CilOperation.Throw),
            Local(array), ArrayStart(element), Store(reference)];

    public static CilInstruction[] Empty(int reference, int length) =>
        [Int(0), I(CilOperation.ConvertNativeInt), Store(reference), Int(0), Store(length)];

    public static CilInstruction ArrayStart(CliTypeIdentity element, string type = "MemoryMarshal", string name = "GetArrayDataReference")
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.ManagedByReference(element), CliTypeIdentity.SzArray(element));
        return new(0, 0, CilOperation.Call, new CilOperand.MethodInstance(new(
            new MethodDefinitionModel(new(CoreLib, 0x06000001), new(CoreLib, 0x02000002), name, true, signature, 1),
            CliTypeIdentity.Named(CoreLib, "System.Runtime.InteropServices", type, isValueType: false), [element], signature)));
    }

    // The instructions at the offsets of their indices.
    public static CilMethodBody Method(params CilInstruction[] code) =>
        new(new MethodDefinitionModel(new(new("fixture"), 0x06000001), new(new("fixture"), 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            8, [], [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
}
