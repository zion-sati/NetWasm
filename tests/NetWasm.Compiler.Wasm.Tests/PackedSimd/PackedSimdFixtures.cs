// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

// A PackedSimd call with its arguments on the evaluation stack, the code written for it and what that code is, in words.
internal sealed class PackedSimdCall
{
    private readonly Dictionary<uint, string> _names = [];

    public PackedSimdCall(MethodInstanceModel method, CliValueKind[] stack, WasmTargetLayout? target = null)
    {
        Instruction = CreateInstructionRequest(CilOperation.Call, stack, maxStack: Math.Max(1, stack.Length));
        Request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(Instruction, method, 0, stack.Length),
            RuntimeIntrinsic.PackedSimdInstruction, null, target ?? WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());
        for (var argument = 0; argument < stack.Length; argument++)
        {
            _names.TryAdd((uint)Request.Local(argument, stack[argument]), $"a{argument}");
        }
        Code = GetCodeWriter(Instruction);
    }

    public InstructionEmissionRequest Instruction { get; }

    public RuntimeIntrinsicEmissionRequest Request { get; }

    public IWasmInstructionWriter Code { get; }

    public static PackedSimdCall Of(CliValueKind result, params CliValueKind[] stack) =>
        new(new MethodInstanceModel(
            new MethodDefinitionModel(Key(0x06000300), TypeKey, "Lowered", true, MethodSignatureModel.Create(result, stack), 1),
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [],
            MethodSignatureModel.Create(result, stack)), stack);

    public PackedSimdLowering Lowering(
        int laneBytes = 4, uint opcode = 0x55, PackedSimdShape shape = PackedSimdShape.Simple, bool floating = false, bool signedLane = false, bool flipsSign = false) =>
        new(Request, new PackedSimdInstruction("instruction", opcode, shape, laneBytes, signedLane, flipsSign, default), opcode, laneBytes, flipsSign, floating);

    public string[] Emitted() =>
        [.. ((RecordingInstructionWriter)Code).ToInstructions().Select(Describe)];

    private string Describe(WasmInstruction item)
    {
        if (item.Opcode == WasmOpcodes.LocalGet) return $"get {Name(item.Operand.UnsignedValue)}";
        if (item.Opcode == WasmOpcodes.LocalSet) return $"set {Name(item.Operand.UnsignedValue)}";
        if (item.Opcode == WasmOpcodes.I32Constant) return $"i32 {item.Operand.SignedValue}";
        if (item.Opcode == WasmOpcodes.SimdPrefixed)
        {
            return item.Operand.Shape switch
            {
                WasmInstructionOperandShape.Bytes => $"const {Convert.ToHexString(item.Operand.Bytes.AsSpan()[1..])}",
                WasmInstructionOperandShape.PrefixedUnsignedLeb128Pair => $"simd {item.Operand.Alignment} {item.Operand.Offset}",
                WasmInstructionOperandShape.PrefixedUnsignedLeb128Triple => $"simd {item.Operand.Alignment} {item.Operand.Offset} {item.Operand.Third}",
                _ => $"simd {item.Operand.UnsignedValue}",
            };
        }
        return item.Operand.Shape == WasmInstructionOperandShape.MemoryArgument
            ? $"op {item.Opcode} align {item.Operand.Alignment}"
            : $"op {item.Opcode}";
    }

    public string NameOf(int local) => Name((uint)local);

    private string Name(uint local) => _names.GetValueOrDefault(local, $"local {local}");
}

internal static class PackedSimdWords
{
    public static string Op<T>(T opcode) => $"op {opcode}";

    public static string Simd(uint opcode) => $"simd {opcode}";

    public static string Pair(uint opcode) => $"simd {opcode} 0";

    public static string Const(params byte[] bytes) => $"const {Convert.ToHexString(bytes)}";

    public static string Memory<T>(T opcode, uint alignment) => $"op {opcode} align {alignment}";
}

// What a lane actor was asked, written as markers into the code so that the order of the asks shows.
internal sealed class RecordingLanes : IPackedSimdLaneChecker, IPackedSimdLaneSelector, IPackedSimdLaneMasker, IPackedSimdShuffleIndexChecker
{
    public List<string> Asked { get; } = [];

    public void Check(PackedSimdLowering lowering, IWasmInstructionWriter code, int argument)
    {
        Asked.Add($"check {argument}");
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Select));
    }

    void IPackedSimdShuffleIndexChecker.Check(PackedSimdLowering lowering, IWasmInstructionWriter code, int argument)
    {
        Asked.Add($"check indices {argument}");
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Select));
    }

    public void Select(PackedSimdLowering lowering, IWasmInstructionWriter code, int vectorArgument, int indexArgument)
    {
        Asked.Add($"select {vectorArgument} {indexArgument}");
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }

    public void Mask(PackedSimdLowering lowering, IWasmInstructionWriter code, int indexArgument)
    {
        Asked.Add($"mask {indexArgument}");
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
    }
}

internal sealed class RecordingExceptions : IImplicitExceptionEmitter
{
    public List<(ManagedExceptionKind Kind, OptionalFunctionIndex ThrowFunction)> Raised { get; } = [];

    public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
        Raised.Add((kind, throwFunctionIndex));
}
