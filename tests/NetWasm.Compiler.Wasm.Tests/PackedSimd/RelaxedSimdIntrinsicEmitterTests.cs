// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

public sealed class RelaxedSimdIntrinsicEmitterTests
{
    [Fact]
    public void PushesTheVectorsInOrderThenTheInstruction()
    {
        var call = Call("DotProductAddNative", "i4", "i1", "u1", "i4");

        new RelaxedSimdIntrinsicEmitter().Emit(call.Request, call.Code);

        Assert.Equal(["get a0", "get a1", "get a2", Simd(0x113), $"set {call.NameOf(call.Request.Local(0, call.Request.Method.Signature.ReturnType))}"],
            call.Emitted());
    }

    [Fact]
    public void AMethodWithNoInstructionIsRefused()
    {
        var call = Call("Other", "i4", "i4");

        Assert.Contains("Other", Assert.Throws<InvalidOperationException>(() =>
            new RelaxedSimdIntrinsicEmitter().Emit(call.Request, call.Code)).Message, StringComparison.Ordinal);
    }

    private static PackedSimdCall Call(string name, string result, params string[] lanes)
    {
        var signature = MethodSignatureModel.Create(Vector(result), [.. lanes.Select(Vector)]);
        return new(new MethodInstanceModel(new MethodDefinitionModel(Key(0x06000300), TypeKey, name, true, signature, 1),
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "RelaxedSimd", false), [], signature),
            [.. lanes.Select(_ => CliValueKind.V128)]);
    }

    private static CliTypeIdentity Vector(string lane) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128`1", true), [CliTypeIdentity.Primitive(lane, CliValueKind.I4)]);
}
