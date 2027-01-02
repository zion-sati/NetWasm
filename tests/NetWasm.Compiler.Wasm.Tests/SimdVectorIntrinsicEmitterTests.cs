// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The classifier gives the emitter only the pairs and lane widths upstream's
// vectors declare; anything else is a compiler fault, which stops emission
// rather than emitting the wrong instruction.
public sealed class SimdVectorIntrinsicEmitterTests
{
    public static TheoryData<RuntimeIntrinsic, string, string> Unsupported() => new()
    {
        { RuntimeIntrinsic.SimdConvert, "i1", "i1" },
        { RuntimeIntrinsic.SimdWidenLower, "i8", "i8" },
        { RuntimeIntrinsic.SimdNarrow, "i1", "i1" },
        { RuntimeIntrinsic.ArrayNativeLength, "i4", "i4" },
    };

    [Theory]
    [MemberData(nameof(Unsupported))]
    public void PairsAndWidthsWithoutALoweringStopEmission(RuntimeIntrinsic intrinsic, string from, string to)
    {
        var source = Vector(from);
        var result = Vector(to);
        var binary = intrinsic is RuntimeIntrinsic.SimdNarrow or RuntimeIntrinsic.ArrayNativeLength;
        CliTypeIdentity[] parameters = binary ? [source, source] : [source];
        var signature = MethodSignatureModel.Create(result, parameters);
        var instruction = CreateInstructionRequest(CilOperation.Call,
            [.. parameters.Select(static _ => CliValueKind.V128)], maxStack: parameters.Length);
        var definition = new MethodDefinitionModel(Key(0x06000200), TypeKey, "Lowered", true, signature, 1);
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, parameters.Length),
            intrinsic, null, WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());
        // Binary has no opcode for an operation that is not one of its own.
        IRuntimeIntrinsicEmitter emitter = intrinsic == RuntimeIntrinsic.ArrayNativeLength
            ? new SimdVectorAddSubtractIntrinsicEmitter(new SimdVectorLaneGuard(new NoExceptions()))
            : intrinsic switch
            {
                RuntimeIntrinsic.SimdConvert => new SimdVectorConvertIntrinsicEmitter(new SimdVectorLaneGuard(new NoExceptions())),
                RuntimeIntrinsic.SimdWidenLower => new SimdVectorWidenIntrinsicEmitter(new SimdVectorLaneGuard(new NoExceptions())),
                _ => new SimdVectorNarrowIntrinsicEmitter(new SimdVectorLaneGuard(new NoExceptions())),
            };

        var exception = Assert.Throws<InvalidOperationException>(() => emitter.Emit(request, GetCodeWriter(instruction)));
        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    // Each family resolves its lanes first: an element type the vectors do not
    // support throws NotSupportedException, as upstream's software implementation
    // does, and the family emits nothing else.
    [Theory]
    [InlineData(RuntimeIntrinsic.SimdAdd)]
    [InlineData(RuntimeIntrinsic.SimdBitwiseAnd)]
    [InlineData(RuntimeIntrinsic.SimdEquals)]
    [InlineData(RuntimeIntrinsic.SimdSum)]
    [InlineData(RuntimeIntrinsic.SimdGetElement)]
    [InlineData(RuntimeIntrinsic.SimdCreateBroadcast)]
    [InlineData(RuntimeIntrinsic.SimdLoad)]
    [InlineData(RuntimeIntrinsic.SimdShuffle)]
    [InlineData(RuntimeIntrinsic.SimdConvert)]
    [InlineData(RuntimeIntrinsic.SimdGetHalf)]
    public void AnUnsupportedElementTypeThrowsNotSupportedInEveryFamily(RuntimeIntrinsic intrinsic)
    {
        var vector = Vector("bool");
        var signature = MethodSignatureModel.Create(vector, vector, vector, vector);
        var instruction = CreateInstructionRequest(CilOperation.Call,
            [CliValueKind.V128, CliValueKind.V128, CliValueKind.V128], maxStack: 3);
        var definition = new MethodDefinitionModel(Key(0x06000202), TypeKey, "Lowered", true, signature, 1);
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, 3),
            intrinsic, null, WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());
        var exceptions = new RecordingExceptions();
        var lanes = new SimdVectorLaneGuard(exceptions);
        IRuntimeIntrinsicEmitter emitter = intrinsic switch
        {
            RuntimeIntrinsic.SimdAdd => new SimdVectorAddSubtractIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdBitwiseAnd => new SimdVectorBitwiseIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdEquals => new SimdVectorMaskComparisonIntrinsicEmitter(lanes, new FixedSimdComparison(SimdComparison.Equal)),
            RuntimeIntrinsic.SimdSum => new SimdVectorSumIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdGetElement => new SimdVectorElementIntrinsicEmitter(lanes, exceptions),
            RuntimeIntrinsic.SimdCreateBroadcast => new SimdVectorCreationIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdLoad => new SimdVectorLoadIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdShuffle => new SimdVectorPermutationIntrinsicEmitter(lanes),
            RuntimeIntrinsic.SimdGetHalf => new SimdVectorHalfIntrinsicEmitter(lanes),
            _ => new SimdVectorConvertIntrinsicEmitter(lanes),
        };

        emitter.Emit(request, GetCodeWriter(instruction));

        Assert.Equal([ManagedExceptionKind.NotSupported], exceptions.Kinds);
    }

    // A Vector64 is a v128 in its low 8 bytes, so a half is at most one shuffle: GetLower and ToVector128Unsafe are the
    // value itself, GetUpper moves the upper bytes down, WithLower, WithUpper and Create join two values' halves, and
    // ToVector128 joins the half to zeros.
    [Theory]
    [InlineData(RuntimeIntrinsic.SimdGetHalf, "GetLower", "")]
    [InlineData(RuntimeIntrinsic.SimdGetHalf, "GetUpper", "get 0,get 0,shuffle 8 8,set 0")]
    [InlineData(RuntimeIntrinsic.SimdWithHalf, "WithLower", "get 1,get 0,shuffle 0 24,set 0")]
    [InlineData(RuntimeIntrinsic.SimdWithHalf, "WithUpper", "get 0,get 1,shuffle 0 16,set 0")]
    [InlineData(RuntimeIntrinsic.SimdCreateFromHalves, "Create", "get 0,get 1,shuffle 0 16,set 0")]
    [InlineData(RuntimeIntrinsic.SimdHalfToVector, "ToVector128", "get 0,zero,shuffle 0 16,set 0")]
    [InlineData(RuntimeIntrinsic.SimdHalfToVector, "ToVector128Unsafe", "")]
    public void AHalfIsAtMostOneShuffle(RuntimeIntrinsic intrinsic, string name, string expected)
    {
        var vector = Vector("i8");
        var half = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector64`1", true),
            [CliTypeIdentity.Primitive("i8", CliValueKind.I8)]);
        Assert.Equal(CliValueKind.V128, half.StackKind);
        CliTypeIdentity[] parameters = intrinsic switch
        {
            RuntimeIntrinsic.SimdGetHalf => [vector],
            RuntimeIntrinsic.SimdWithHalf => [vector, half],
            RuntimeIntrinsic.SimdCreateFromHalves => [half, half],
            _ => [half],
        };
        var signature = MethodSignatureModel.Create(intrinsic == RuntimeIntrinsic.SimdGetHalf ? half : vector, parameters);
        var instruction = CreateInstructionRequest(CilOperation.Call,
            [.. parameters.Select(static type => type.StackKind)], maxStack: parameters.Length);
        var definition = new MethodDefinitionModel(Key(0x06000203), TypeKey, name, true, signature, 1) { GenericArity = 1 };
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, parameters.Length),
            intrinsic, null, WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());

        new SimdVectorHalfIntrinsicEmitter(new SimdVectorLaneGuard(new NoExceptions())).Emit(request, GetCodeWriter(instruction));

        var locals = new Dictionary<uint, int> { [(uint)request.Local(0, CliValueKind.V128)] = 0 };
        if (parameters.Length > 1)
        {
            locals[(uint)request.Local(1, CliValueKind.V128)] = 1;
        }
        var described = ((RecordingInstructionWriter)GetCodeWriter(instruction)).ToInstructions().Select(item =>
            item.Opcode == WasmOpcodes.LocalGet ? $"get {locals[item.Operand.UnsignedValue]}"
            : item.Opcode == WasmOpcodes.LocalSet ? $"set {locals[item.Operand.UnsignedValue]}"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.V128Constant, .. var zeros] && zeros.All(static b => b == 0) ? "zero"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.I8x16Shuffle, .. var lanes]
                ? $"shuffle {lanes[0]} {lanes[8]}"
                : "other");
        Assert.Equal(expected, string.Join(',', described));
    }

    // A constant shuffle whose lanes aarch64 lowers to one instruction (DedicatedLanePermutations) reads the vector
    // twice when every lane is in range, and the vector and zero when a lane past the last reads zero (16), with its
    // byte lanes, or a dedicated immediate reading the same bytes (the halves swapped are ext 8), as the immediate; any
    // other swizzles the vector by a constant of its lanes.
    [Theory]
    [InlineData(0x0302010007060504L, 0x0b0a09080f0e0d0cL, "get,get,shuffle 4 12,set")]
    [InlineData(0x1303120211011000L, 0x1707160615051404L, "get,zero,shuffle 0 4,set")]
    [InlineData(0x0f0e0d0c0b0a0908L, 0x0706050403020100L, "get,get,shuffle 8 16,set")]
    [InlineData(0x1010101003020100L, 0x0f0e0d0c0b0a0908L, "get,const 0 8,swizzle,set")]
    [InlineData(0x09080b0a0d0c0f0eL, 0x0100030205040706L, "get,const 14 6,swizzle,set")]
    public void AConstantShuffleIsOneImmediateShuffleOrASwizzle(long low, long high, string expected)
    {
        var request = CreateInstructionRequest(CilOperation.ShuffleConstant, [CliValueKind.V128],
            new CilOperand.VectorBytes(low, high), maxStack: 1);
        var command = new ConstantVectorEmitter(new RecordingLayoutProvider()).Commands
            .Single(static command => command.Operation == CilOperation.ShuffleConstant);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var described = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().Select(item =>
            item.Opcode == WasmOpcodes.LocalGet ? "get"
            : item.Opcode == WasmOpcodes.LocalSet ? "set"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.V128Constant, .. var zeros] && zeros.All(static b => b == 0) ? "zero"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.V128Constant, .. var constant]
                ? $"const {constant[0]} {constant[8]}"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.I8x16Shuffle, .. var lanes]
                ? $"shuffle {lanes[0]} {lanes[8]}"
            : item.Opcode == WasmOpcodes.SimdPrefixed && item.Operand.UnsignedValue == WasmSimdOpcodes.I8x16Swizzle
                ? "swizzle"
                : "other");
        Assert.Equal(expected, string.Join(',', described));
    }

    // Two vectors by constant lanes: always the one immediate shuffle, the first vector its first operand, and one vector left.
    [Fact]
    public void AConstantShuffleOfAPairIsOneImmediateShuffle()
    {
        var request = CreateInstructionRequest(CilOperation.ShufflePairConstant, [CliValueKind.I4, CliValueKind.V128, CliValueKind.V128],
            new CilOperand.VectorBytes(0x1303120211011000L, 0x1F0F1E0E1D0D1C0CL), maxStack: 3);
        var command = new ConstantVectorEmitter(new RecordingLayoutProvider()).Commands
            .Single(static command => command.Operation == CilOperation.ShufflePairConstant);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var emitted = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.LocalGet, WasmOpcodes.SimdPrefixed, WasmOpcodes.LocalSet],
            emitted.Select(static instruction => instruction.Opcode));
        var lower = emitted[0].Operand.UnsignedValue;
        Assert.NotEqual(lower, emitted[1].Operand.UnsignedValue);
        Assert.Equal(lower, emitted[3].Operand.UnsignedValue);
        Assert.Equal(
            new byte[] { (byte)WasmSimdOpcodes.I8x16Shuffle, 0, 16, 1, 17, 2, 18, 3, 19, 12, 28, 13, 29, 14, 30, 15, 31 },
            emitted[2].Operand.Bytes.ToArray());
        Assert.Equal([CliValueKind.I4, CliValueKind.V128], request.Stack);
    }

    // A constant vector is one v128.const of its bytes, lowest first, pushed as a vector.
    [Fact]
    public void AConstantVectorIsOneVectorConstant()
    {
        var request = CreateInstructionRequest(CilOperation.LoadVector128, [],
            new CilOperand.VectorBytes(0x0706050403020100L, unchecked((long)0xf0e0d0c0b0a09080UL)), maxStack: 1);
        var command = new ConstantVectorEmitter(new RecordingLayoutProvider()).Commands
            .Single(static command => command.Operation == CilOperation.LoadVector128);

        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var emitted = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        Assert.Equal(2, emitted.Length);
        Assert.Equal(
            new byte[] { (byte)WasmSimdOpcodes.V128Constant, 0, 1, 2, 3, 4, 5, 6, 7, 0x80, 0x90, 0xa0, 0xb0, 0xc0, 0xd0, 0xe0, 0xf0 },
            emitted[0].Operand.Bytes.ToArray());
        Assert.Equal(WasmOpcodes.LocalSet, emitted[1].Opcode);
        Assert.Equal([CliValueKind.V128], request.Stack);
    }

    // PackedSimd.Shuffle of indices only known at run time: ArgumentOutOfRangeException when one is past 31, then a swizzle of
    // the first source and one of the second with the indices less 16, joined.
    [Theory]
    [InlineData("u1")]
    [InlineData("i1")]
    public void PackedSimdShuffleChecksItsIndicesThenSwizzlesTwice(string element)
    {
        var vector = Vector(element);
        var signature = MethodSignatureModel.Create(vector, vector, vector, vector);
        var instruction = CreateInstructionRequest(CilOperation.Call,
            [CliValueKind.V128, CliValueKind.V128, CliValueKind.V128], maxStack: 3);
        var definition = new MethodDefinitionModel(Key(0x06000204), TypeKey, "Shuffle", true, signature, 1);
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, 3),
            RuntimeIntrinsic.PackedSimdInstruction, null, WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());

        var exceptions = new RecordingExceptions();

        PackedSimdIntrinsicEmitterFactory.Create(exceptions).Emit(request, GetCodeWriter(instruction));

        var locals = Enumerable.Range(0, 3).ToDictionary(argument => (uint)request.Local(argument, CliValueKind.V128));
        var described = ((RecordingInstructionWriter)GetCodeWriter(instruction)).ToInstructions().Select(item =>
            item.Opcode == WasmOpcodes.LocalGet ? $"get {locals[item.Operand.UnsignedValue]}"
            : item.Opcode == WasmOpcodes.LocalSet ? $"set {locals[item.Operand.UnsignedValue]}"
            : item.Operand.Bytes is [(byte)WasmSimdOpcodes.V128Constant, .. var lanes] ? $"const {string.Join(' ', lanes.Distinct())}"
            : item.Opcode == WasmOpcodes.If ? "if"
            : item.Opcode == WasmOpcodes.End ? "end"
            : item.Opcode != WasmOpcodes.SimdPrefixed ? "other"
            : item.Operand.UnsignedValue switch
            {
                WasmSimdOpcodes.V128And => "and",
                WasmSimdOpcodes.V128AnyTrue => "any",
                WasmSimdOpcodes.I8x16Swizzle => "swizzle",
                WasmSimdOpcodes.I8x16Subtract => "sub",
                WasmSimdOpcodes.V128Or => "or",
                _ => "other",
            });
        Assert.Equal(
            "get 2,const 224,and,any,if,end,get 0,get 2,swizzle,get 1,get 2,const 16,sub,swizzle,or,set 0", string.Join(',', described));
        Assert.Equal([ManagedExceptionKind.ArgumentOutOfRange], exceptions.Kinds);
    }

    // PackedSimd lowers only the overloads in its table.
    [Fact]
    public void APackedSimdMethodWithoutAnInstructionStopsEmission()
    {
        var vector = Vector("i4");
        var signature = MethodSignatureModel.Create(vector, vector);
        var instruction = CreateInstructionRequest(CilOperation.Call, [CliValueKind.V128], maxStack: 1);
        var definition = new MethodDefinitionModel(Key(0x06000201), TypeKey, "Unlisted", true, signature, 1);
        var method = new MethodInstanceModel(definition,
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature);
        var request = new RuntimeIntrinsicEmissionRequest(
            new CallEmissionRequest(instruction, method, 0, 1),
            RuntimeIntrinsic.PackedSimdInstruction, null, WasmTargetLayout.Wasm32, CreateFunctionIndexResolver());

        var exception = Assert.Throws<InvalidOperationException>(() =>
            PackedSimdIntrinsicEmitterFactory.Create(new NoExceptions()).Emit(request, GetCodeWriter(instruction)));
        Assert.Contains("Unlisted has no PackedSimd lowering", exception.Message, StringComparison.Ordinal);
    }

    private static CliTypeIdentity Vector(string element) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true),
        [CliTypeIdentity.Primitive(element, element == "i8" ? CliValueKind.I8 : CliValueKind.I4)]);

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }

    private sealed class NoExceptions : IImplicitExceptionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            throw new InvalidOperationException("The emitter raised a managed exception.");
    }
}
