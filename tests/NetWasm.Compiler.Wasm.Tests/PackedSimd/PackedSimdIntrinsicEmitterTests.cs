// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

public sealed class PackedSimdIntrinsicEmitterTests
{
    private readonly List<(PackedSimdShape Shape, PackedSimdLowering Lowering)> _lowered = [];

    // Real overloads of the PackedSimd table, written as the key of the table they are found by.
    private static MethodInstanceModel Method(string key, out CliValueKind[] stack, out CliValueKind result)
    {
        var name = key[..key.IndexOf('(', StringComparison.Ordinal)];
        var parameters = key[(key.IndexOf('(', StringComparison.Ordinal) + 1)..^1].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Parameter).ToArray();
        var returnType = name switch
        {
            "ExtractScalar" => Scalar(Element(parameters[0])),
            "StoreSelectedScalar" => CliTypeIdentity.FromStackKind(CliValueKind.Void),
            _ => parameters.FirstOrDefault(parameter => parameter.StackKind == CliValueKind.V128) ?? parameters[0],
        };
        var signature = MethodSignatureModel.Create(returnType, parameters);
        stack = [.. parameters.Select(parameter => parameter.StackKind)];
        result = returnType.StackKind;
        return new MethodInstanceModel(
            new MethodDefinitionModel(Key(0x06000310), TypeKey, name, true, signature, 1),
            CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature);
    }

    private static CliTypeIdentity Parameter(string token) => token[0] switch
    {
        'v' => CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true), [Scalar(token[2..])]),
        'p' => CliTypeIdentity.UnmanagedPointer(Scalar(token[2..])),
        _ => Scalar(token[2..]),
    };

    private static string Element(CliTypeIdentity parameter) => parameter.TypeArguments[0].CanonicalName["primitive:".Length..];

    private static CliTypeIdentity Scalar(string element) => CliTypeIdentity.Primitive(element, element switch
    {
        "i8" or "u8" => CliValueKind.I8,
        "f4" => CliValueKind.F4,
        "f8" => CliValueKind.F8,
        "nativeint" or "nativeuint" => CliValueKind.NativeInt,
        _ => CliValueKind.I4,
    });

    private PackedSimdIntrinsicEmitter Create(Dictionary<PackedSimdShape, IPackedSimdShapeEmitter>? shapes = null) =>
        new(shapes ?? Enum.GetValues<PackedSimdShape>().ToDictionary(shape => shape, shape => (IPackedSimdShapeEmitter)new RecordingShape(shape, _lowered)));

    private PackedSimdCall Lower(string key, WasmTargetLayout? target = null)
    {
        var method = Method(key, out var stack, out _);
        var call = new PackedSimdCall(method, stack, target);
        Create().Emit(call.Request, call.Code);
        return call;
    }

    [Theory]
    [InlineData("Add(v:i4,v:i4)", PackedSimdShape.Simple)]
    [InlineData("LoadScalarAndSplatVector128(p:f4)", PackedSimdShape.Memory)]
    [InlineData("ExtractScalar(v:i4,s:u1)", PackedSimdShape.ExtractLane)]
    [InlineData("ReplaceScalar(v:i4,s:u1,s:i4)", PackedSimdShape.ReplaceLane)]
    [InlineData("LoadScalarAndInsert(p:i4,v:i4,s:u1)", PackedSimdShape.LoadLane)]
    [InlineData("StoreSelectedScalar(p:f4,v:f4,s:u1)", PackedSimdShape.StoreLane)]
    [InlineData("Shuffle(v:u1,v:u1,v:u1)", PackedSimdShape.Shuffle)]
    public void EachShapeIsLoweredByItsOwnEmitter(string key, PackedSimdShape shape)
    {
        Lower(key);

        Assert.Equal([shape], _lowered.Select(lowered => lowered.Shape));
        Assert.Equal(shape, _lowered[0].Lowering.Instruction.Shape);
    }

    [Fact]
    public void ANarrowOverloadKeepsItsOwnWidthOnEitherTarget()
    {
        Lower("Add(v:i4,v:i4)", WasmTargetLayout.Wasm64);

        var lowering = _lowered.Single().Lowering;
        Assert.Equal((0xaeu, 4, false, false), (lowering.Opcode, lowering.LaneBytes, lowering.FlipsSign, lowering.Floating));
    }

    [Fact]
    public void ANativeWidthOverloadOnWasm32IsTheNarrowInstruction()
    {
        Lower("CompareLessThan(v:nativeuint,v:nativeuint)", WasmTargetLayout.Wasm32);

        var lowering = _lowered.Single().Lowering;
        Assert.Equal((0x3au, 4, false), (lowering.Opcode, lowering.LaneBytes, lowering.FlipsSign));
    }

    [Fact]
    public void ANativeWidthOverloadOnWasm64IsTheWideInstructionAndItsUnsignedComparisonFlipsTheSign()
    {
        Lower("CompareLessThan(v:nativeuint,v:nativeuint)", WasmTargetLayout.Wasm64);

        var lowering = _lowered.Single().Lowering;
        Assert.Equal((0xd8u, 8, true), (lowering.Opcode, lowering.LaneBytes, lowering.FlipsSign));
    }

    [Theory]
    [InlineData("ExtractScalar(v:f4,s:u1)", true, false)]
    [InlineData("ExtractScalar(v:f8,s:u1)", true, false)]
    [InlineData("ExtractScalar(v:i1,s:u1)", false, true)]
    [InlineData("ExtractScalar(v:u1,s:u1)", false, false)]
    public void ALaneOfFloatsIsFloatingAndASignedLaneIsSigned(string key, bool floating, bool signedLane)
    {
        Lower(key);

        var lowering = _lowered.Single().Lowering;
        Assert.Equal((floating, signedLane), (lowering.Floating, lowering.Instruction.SignedLane));
    }

    [Fact]
    public void AResultIsStoredToTheFirstArgumentsLocalAfterTheShapeIsEmitted()
    {
        var method = Method("Add(v:i4,v:i4)", out var stack, out var result);
        var call = new PackedSimdCall(method, stack);

        Create().Emit(call.Request, call.Code);

        Assert.Equal([Op(WasmOpcodes.Select), $"set {call.NameOf(call.Request.Local(0, result))}"], call.Emitted());
    }

    [Fact]
    public void AScalarResultIsStoredToALocalOfItsOwnKind()
    {
        var method = Method("ExtractScalar(v:f4,s:u1)", out var stack, out var result);
        var call = new PackedSimdCall(method, stack);

        Create().Emit(call.Request, call.Code);

        Assert.Equal(CliValueKind.F4, result);
        Assert.Equal([Op(WasmOpcodes.Select), $"set {call.NameOf(call.Request.Local(0, CliValueKind.F4))}"], call.Emitted());
    }

    [Fact]
    public void AMethodWithoutAResultStoresNothing()
    {
        var call = Lower("StoreSelectedScalar(p:f4,v:f4,s:u1)");

        Assert.Equal([Op(WasmOpcodes.Select)], call.Emitted());
    }

    // PackedSimd lowers only the overloads in its table.
    [Fact]
    public void AMethodWithoutAnInstructionStopsEmissionBeforeAnyShapeIsEmitted()
    {
        var vector = Parameter("v:i4");
        var signature = MethodSignatureModel.Create(vector, vector);
        var call = new PackedSimdCall(
            new MethodInstanceModel(
                new MethodDefinitionModel(Key(0x06000311), TypeKey, "Unlisted", true, signature, 1),
                CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics.Wasm", "PackedSimd", false), [], signature),
            [CliValueKind.V128]);

        var exception = Assert.Throws<InvalidOperationException>(() => Create().Emit(call.Request, call.Code));

        Assert.Contains("Unlisted has no PackedSimd lowering", exception.Message, StringComparison.Ordinal);
        Assert.Empty(_lowered);
        Assert.Empty(call.Emitted());
    }

    [Fact]
    public void ASetOfEmittersMissingAShapeIsRejectedWhenTheEmitterIsMade()
    {
        var shapes = Enum.GetValues<PackedSimdShape>().Where(shape => shape != PackedSimdShape.Shuffle)
            .ToDictionary(shape => shape, shape => (IPackedSimdShapeEmitter)new RecordingShape(shape, _lowered));

        var exception = Assert.Throws<ArgumentException>(() => Create(shapes));

        Assert.Contains("Shuffle", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingEmitters() => Assert.Throws<ArgumentNullException>(() => new PackedSimdIntrinsicEmitter(null!));

    private sealed class RecordingShape(PackedSimdShape shape, List<(PackedSimdShape, PackedSimdLowering)> lowered) : IPackedSimdShapeEmitter
    {
        public void Emit(PackedSimdLowering lowering, IWasmInstructionWriter code)
        {
            lowered.Add((shape, lowering));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Select));
        }
    }
}
