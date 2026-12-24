// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;

namespace NetWasm.Compiler.Wasm.Tests.DivRem;

internal static class DivRemWords
{
    // The code, in words: a local is get or set with its index, a constant carries its value, anything else is its opcode.
    public static string[] Describe(IEnumerable<WasmInstruction> code) =>
        [.. code.Select(item =>
            item.Opcode == WasmOpcodes.LocalGet ? $"get {item.Operand.UnsignedValue}"
            : item.Opcode == WasmOpcodes.LocalSet ? $"set {item.Operand.UnsignedValue}"
            : item.Opcode == WasmOpcodes.I32Constant ? $"i32 {item.Operand.SignedValue}"
            : item.Opcode == WasmOpcodes.I64Constant ? $"i64 {item.Operand.Signed64Value}"
            : item.Operand.Shape == WasmInstructionOperandShape.MemoryArgument ? $"op {item.Opcode} align {item.Operand.Alignment}"
            : $"op {item.Opcode}")];

    public static string[] Written(IWasmInstructionWriter code) => Describe(((RecordingInstructionWriter)code).ToInstructions());

    public static string Op<T>(T opcode) => $"op {opcode}";
}

// What a DivRem call is made of for each integral element, the request for it and the operation read from it.
internal static class DivRemFixtures
{
    public static readonly string[] Primitives = ["i1", "u1", "i2", "u2", "char", "i4", "u4", "i8", "u8", "nativeint", "nativeuint"];

    public static CliValueKind Kind(string primitive) => primitive switch
    {
        "i8" or "u8" => CliValueKind.I8,
        "nativeint" or "nativeuint" => CliValueKind.NativeInt,
        _ => CliValueKind.I4,
    };

    public static int Size(string primitive, WasmTargetLayout target) => primitive switch
    {
        "i1" or "u1" => 1,
        "i2" or "u2" or "char" => 2,
        "i8" or "u8" => 8,
        "nativeint" or "nativeuint" => target.AddressSize,
        _ => 4,
    };

    public static CliTypeIdentity Element(string primitive) => CliTypeIdentity.Primitive(primitive, Kind(primitive));

    public static CliTypeIdentity Tuple(params CliTypeIdentity[] elements) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "ValueTuple`2", true), [.. elements]);

    // The context the call is lowered in: the result is promoted to the scalar locals 40 and 41 or lives in the value frame.
    public static MethodEmissionContext Context(string primitive, WasmTargetLayout target, bool promoted)
    {
        var context = CreateMethodEmissionContext(2);
        if (promoted)
        {
            return context with
            {
                TransientAggregatePromotions = new(
                    new TransientAggregatePromotionPlan(ImmutableDictionary<int, CliTypeIdentity>.Empty.Add(0, Element(primitive)), [], [], []),
                    ImmutableDictionary<int, TransientAggregateScalarLocals>.Empty.Add(0, new(40, 41))),
            };
        }
        return context with
        {
            TransientAggregatePromotions = TransientAggregatePromotionLayout.Empty,
            ValueLayout = context.ValueLayout with
            {
                Size = Size(primitive, target) * 2,
                TemporaryOffsets = ImmutableDictionary<int, int>.Empty.Add(0, 0),
            },
        };
    }

    // The DivRem of two elements, with the proofs the body carries of its divisor and its overflow.
    public static RuntimeIntrinsicEmissionRequest Request(
        CliTypeIdentity element, CliTypeIdentity result, MethodEmissionContext context, WasmTargetLayout target,
        int consumed = 2, bool nonZero = false, bool nonOverflowing = false, CliTypeIdentity? second = null, bool oneParameter = false)
    {
        var signature = oneParameter
            ? MethodSignatureModel.Create(result, element)
            : MethodSignatureModel.Create(result, element, second ?? element);
        var method = new MethodInstanceModel(
            new MethodDefinitionModel(Key(0x06000100), TypeKey, "DivRem", true, signature, 1),
            CliTypeIdentity.Named(Assembly, "System", "Math", false), [], signature);
        var instruction = CreateInstructionRequest(
            CilOperation.Call, [element.StackKind, element.StackKind], context: context, maxStack: 2, nonZero: nonZero, nonOverflowing: nonOverflowing);
        return new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, consumed),
            RuntimeIntrinsic.IntegerDivRem, null, target, CreateFunctionIndexResolver());
    }

    public static RuntimeIntrinsicEmissionRequest Request(
        string primitive, WasmTargetLayout target, bool promoted = false, bool nonZero = false, bool nonOverflowing = false)
    {
        var element = Element(primitive);
        return Request(element, Tuple(element, element), Context(primitive, target, promoted), target, nonZero: nonZero, nonOverflowing: nonOverflowing);
    }

    // The element and the two-element result take the sizes they would on the target; a wrong result size is the one to fail.
    public sealed class TupleLayouts(CliTypeIdentity tuple, CliTypeIdentity element, int elementSize, int resultSize) : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type) =>
            type.Equals(tuple)
                ? new(type, resultSize, elementSize, [])
                : type.Equals(element)
                    ? new(type, elementSize, elementSize, [])
                    : throw new InvalidOperationException(type.CanonicalName);
    }

    public static DivRemOperation Operation(
        string primitive, WasmTargetLayout target, bool promoted = false, bool nonZero = false, bool nonOverflowing = false)
    {
        var request = Request(primitive, target, promoted, nonZero, nonOverflowing);
        var element = Element(primitive);
        var size = Size(primitive, target);
        return new DivRemOperationReader(new RecordingLayoutProvider(target), new TupleLayouts(Tuple(element, element), element, size, size * 2)).Read(request);
    }
}

internal sealed class RecordingExceptionKinds : IImplicitExceptionEmitter
{
    public List<ManagedExceptionKind> Kinds { get; } = [];

    public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) => Kinds.Add(kind);
}

// A guard emitter that writes a marker and says what it was asked.
internal sealed class MarkingGuards : IDivRemGuardEmitter
{
    public List<DivRemOperation> Asked { get; } = [];

    public void Emit(DivRemOperation operation, IWasmInstructionWriter code)
    {
        Asked.Add(operation);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Select));
    }
}
