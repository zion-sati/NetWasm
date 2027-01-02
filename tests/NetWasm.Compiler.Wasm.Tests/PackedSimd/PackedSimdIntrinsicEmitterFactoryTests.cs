// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

public sealed class PackedSimdIntrinsicEmitterFactoryTests
{
    // A shuffle is lowered whole by what the factory makes, its index check with the exception emitter it is given.
    [Fact]
    public void TheEmitterTheFactoryMakesLowersAShuffleWithTheExceptionEmitterItIsGiven()
    {
        var exceptions = new RecordingExceptions();
        var vector = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true), [CliTypeIdentity.Primitive("u1", CliValueKind.I4)]);
        var signature = MethodSignatureModel.Create(vector, vector, vector, vector);
        var shuffle = new PackedSimdCall(
            new MethodInstanceModel(
                new MethodDefinitionModel(Key(0x06000312), TypeKey, "Shuffle", true, signature, 1),
                CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature),
            [CliValueKind.V128, CliValueKind.V128, CliValueKind.V128]);

        PackedSimdIntrinsicEmitterFactory.Create(exceptions).Emit(shuffle.Request, shuffle.Code);

        Assert.Equal(
            [
                "get a2", Const(Enumerable.Repeat((byte)0xE0, 16).ToArray()), Simd(WasmSimdOpcodes.V128And), Simd(WasmSimdOpcodes.V128AnyTrue),
                Op(WasmOpcodes.If), Op(WasmOpcodes.End),
                "get a0", "get a2", Simd(WasmSimdOpcodes.I8x16Swizzle), "get a1", "get a2", Const(Enumerable.Repeat((byte)16, 16).ToArray()),
                Simd(WasmSimdOpcodes.I8x16Subtract), Simd(WasmSimdOpcodes.I8x16Swizzle), Simd(WasmSimdOpcodes.V128Or), "set a0",
            ],
            shuffle.Emitted());
        Assert.Equal([(ManagedExceptionKind.ArgumentOutOfRange, shuffle.Instruction.Context.ManagedThrowFunction)], exceptions.Raised);
    }

    [Fact]
    public void AnExtractedLaneRaisesTheExceptionEmitterTheFactoryWasGiven()
    {
        var exceptions = new RecordingExceptions();
        var vector = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var scalar = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var signature = MethodSignatureModel.Create(scalar, vector, CliTypeIdentity.Primitive("u1", CliValueKind.I4));
        var extract = new PackedSimdCall(
            new MethodInstanceModel(
                new MethodDefinitionModel(Key(0x06000313), TypeKey, "ExtractScalar", true, signature, 1),
                CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature),
            [CliValueKind.V128, CliValueKind.I4]);

        PackedSimdIntrinsicEmitterFactory.Create(exceptions).Emit(extract.Request, extract.Code);

        Assert.Equal([(ManagedExceptionKind.ArgumentOutOfRange, extract.Instruction.Context.ManagedThrowFunction)], exceptions.Raised);
    }
}
