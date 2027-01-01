// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// Runs a vector intrinsic's emitter over a lane guard that answers as told and renders what it wrote.
internal static class SimdEmitterRuns
{
    private static readonly CliTypeIdentity Element = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    public static SimdLaneShape Shape(string name) => Enum.Parse<SimdLaneShape>(name);

    public static SimdVectorLanes Lanes(SimdLaneShape lane, bool unsigned = false, SimdLaneShape? result = null, bool resultUnsigned = false) =>
        new(Element, new(lane, unsigned), new(result ?? lane, resultUnsigned));

    // The instructions the emitter wrote for a call of arguments vectors, one per item: get and set name the argument's
    // number, a simd instruction its opcode (and lane), a shuffle its byte lanes, anything else its opcode.
    public static CliTypeIdentity Scalar(CliValueKind kind) => CliTypeIdentity.Primitive(kind switch
    {
        CliValueKind.F4 => "f4",
        CliValueKind.F8 => "f8",
        CliValueKind.I8 => "i8",
        _ => "i4",
    }, kind);

    // A scalar in place of the vector at an argument: scalars[argument], when it is given and not null.
    public static string Emit(Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter, RuntimeIntrinsic intrinsic,
        int arguments, bool resolved, SimdVectorLanes lanes, params CliTypeIdentity?[] scalars) =>
        EmitReturning(emitter, intrinsic, arguments, resolved, lanes, null, scalars);

    // The same for a method that returns a scalar, which is stored in a local of its own.
    public static string EmitReturning(Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter, RuntimeIntrinsic intrinsic,
        int arguments, bool resolved, SimdVectorLanes lanes, CliTypeIdentity? returns, params CliTypeIdentity?[] scalars) =>
        EmitNamed("Lowered", emitter, intrinsic, arguments, resolved, lanes, returns, scalars);

    // The same for a method of the given name, which some emitters read.
    public static string EmitNamed(string name, Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter,
        RuntimeIntrinsic intrinsic, int arguments, bool resolved, SimdVectorLanes lanes, CliTypeIdentity? returns,
        params CliTypeIdentity?[] scalars) =>
        EmitOn(WasmTargetLayout.Wasm32, name, emitter, intrinsic, arguments, resolved, lanes, returns, scalars);

    // The same with relaxed SIMD on.
    public static string EmitRelaxed(string name, Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter,
        RuntimeIntrinsic intrinsic, int arguments, bool resolved, SimdVectorLanes lanes, params CliTypeIdentity?[] scalars) =>
        Emit(relaxed: true, WasmTargetLayout.Wasm32, name, emitter, intrinsic, arguments, resolved, lanes, null, scalars);

    // The same on a target, whose address width some emitters read.
    public static string EmitOn(WasmTargetLayout target, string name, Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter,
        RuntimeIntrinsic intrinsic, int arguments, bool resolved, SimdVectorLanes lanes, CliTypeIdentity? returns,
        params CliTypeIdentity?[] scalars) =>
        Emit(relaxed: false, target, name, emitter, intrinsic, arguments, resolved, lanes, returns, scalars);

    private static string Emit(bool relaxed, WasmTargetLayout target, string name,
        Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter, RuntimeIntrinsic intrinsic, int arguments,
        bool resolved, SimdVectorLanes lanes, CliTypeIdentity? returns, CliTypeIdentity?[] scalars)
    {
        var vector = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true), [Element]);
        var parameters = Enumerable.Range(0, arguments)
            .Select(argument => argument < scalars.Length && scalars[argument] is { } scalar ? scalar : vector).ToArray();
        var signature = MethodSignatureModel.Create(returns ?? vector, parameters);
        var instruction = CreateInstructionRequest(CilOperation.Call,
            [.. parameters.Select(static parameter => parameter.StackKind)], maxStack: Math.Max(arguments, 1));
        if (relaxed)
        {
            var writer = (RecordingInstructionWriter)GetCodeWriter(instruction);
            instruction = instruction with { Target = instruction.Target with { RelaxedSimd = true } };
            RegisterInstructionWriter(instruction, writer);
        }
        var definition = new MethodDefinitionModel(Key(0x06000300), TypeKey, name, true, signature, 1);
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, arguments),
            intrinsic, null, target, CreateFunctionIndexResolver());

        emitter(new FixedLanes(resolved, lanes)).Emit(request, GetCodeWriter(instruction));

        var locals = Enumerable.Range(0, arguments).ToDictionary(
            argument => (uint)request.Local(argument, signature.ParameterTypes[argument]), argument => argument.ToString(CultureInfo.InvariantCulture));
        // The result goes to the first operand's local when that is a vector; after a scalar first operand it has its own.
        locals.TryAdd((uint)request.Local(0, signature.ReturnType), "r");
        return string.Join(',', ((RecordingInstructionWriter)GetCodeWriter(instruction)).ToInstructions().Select(item =>
            item.Opcode == WasmOpcodes.LocalGet ? $"get {locals[item.Operand.UnsignedValue]}"
            : item.Opcode == WasmOpcodes.LocalSet ? $"set {locals[item.Operand.UnsignedValue]}"
            : item.Opcode == WasmOpcodes.SimdPrefixed && item.Operand.Bytes is [(byte)WasmSimdOpcodes.I8x16Shuffle, .. var lanesBytes]
                ? $"shuffle {string.Join(' ', lanesBytes)}"
            : item.Opcode == WasmOpcodes.SimdPrefixed && item.Operand.Shape == WasmInstructionOperandShape.Bytes
                ? $"simd bytes {string.Join(' ', item.Operand.Bytes.Select(static value => value.ToString("x", CultureInfo.InvariantCulture)))}"
            : item.Opcode == WasmOpcodes.SimdPrefixed && item.Operand.Shape == WasmInstructionOperandShape.PrefixedUnsignedLeb128Pair
                ? $"simd {item.Operand.Alignment:x} {item.Operand.Offset}"
            : item.Opcode == WasmOpcodes.SimdPrefixed && item.Operand.Shape == WasmInstructionOperandShape.PrefixedUnsignedLeb128Triple
                ? $"simd {item.Operand.Alignment:x} {item.Operand.Offset} {item.Operand.Third}"
            : item.Opcode == WasmOpcodes.SimdPrefixed ? $"simd {item.Operand.UnsignedValue:x}"
            : item.Opcode == WasmOpcodes.Prefixed ? $"prefixed {item.Operand.UnsignedValue}"
            : item.Operand.Shape == WasmInstructionOperandShape.SignedLeb128 ? $"op {item.Opcode:x} {item.Operand.SignedValue}"
            : item.Operand.Shape == WasmInstructionOperandShape.SignedLeb12864 ? $"op {item.Opcode:x} {item.Operand.Signed64Value}"
            : $"op {item.Opcode:x}"));
    }

    // Records the managed exception each check would throw, in order.
    public sealed class RecordedExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }

    private sealed class FixedLanes(bool resolved, SimdVectorLanes lanes) : ISimdVectorLaneGuard
    {
        public bool TryResolve(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, out SimdVectorLanes result)
        {
            result = lanes;
            return resolved;
        }
    }
}
