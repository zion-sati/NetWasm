// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The guard reads an operation's lanes from the vector that decides them, and raises NotSupportedException for an element
// type the vectors do not support.
public sealed class SimdVectorLaneGuardTests
{
    [Theory]
    [InlineData("i1", nameof(SimdLaneShape.I8), false)]
    [InlineData("u1", nameof(SimdLaneShape.I8), true)]
    [InlineData("i2", nameof(SimdLaneShape.I16), false)]
    [InlineData("u2", nameof(SimdLaneShape.I16), true)]
    [InlineData("i4", nameof(SimdLaneShape.I32), false)]
    [InlineData("u4", nameof(SimdLaneShape.I32), true)]
    [InlineData("i8", nameof(SimdLaneShape.I64), false)]
    [InlineData("u8", nameof(SimdLaneShape.I64), true)]
    [InlineData("f4", nameof(SimdLaneShape.F32), false)]
    [InlineData("f8", nameof(SimdLaneShape.F64), false)]
    public void EachElementTypeHasItsLanes(string element, string shape, bool isUnsigned) =>
        AssertLane(shape, isUnsigned, Resolve(RuntimeIntrinsic.SimdAdd, Vector(element), [Vector(element), Vector(element)]).Lane);

    [Theory]
    [InlineData("nativeint", false)]
    [InlineData("nativeuint", true)]
    public void ANativeIntegersLanesAreAsWideAsTheTargetsAddresses(string element, bool isUnsigned)
    {
        AssertLane("I32", isUnsigned, Resolve(RuntimeIntrinsic.SimdAdd, Vector(element), [Vector(element)]).Lane);
        AssertLane("I64", isUnsigned,
            Resolve(RuntimeIntrinsic.SimdAdd, Vector(element), [Vector(element)], target: WasmTargetLayout.Wasm64).Lane);
    }

    // Indices and Create have no vector operand, and a product may take its scalar first.
    [Theory]
    [InlineData(nameof(RuntimeIntrinsic.SimdIndices))]
    [InlineData(nameof(RuntimeIntrinsic.SimdCreateBroadcast))]
    [InlineData(nameof(RuntimeIntrinsic.SimdMultiply))]
    public void AnOperationWithoutALeadingVectorTakesItsResultsLanes(string intrinsic) =>
        AssertLane("I16", false, Resolve(Enum.Parse<RuntimeIntrinsic>(intrinsic), Vector("i2"), []).Lane);

    [Fact]
    public void AConditionalSelectTakesTheLanesOfWhatItSelects() =>
        AssertLane("F32", false, Resolve(RuntimeIntrinsic.SimdConditionalSelect, Vector("f4"), [Vector("i4"), Vector("f4"), Vector("f4")]).Lane);

    [Fact]
    public void AnInstanceMethodTakesTheLanesOfItsVector() =>
        AssertLane("I8", true, Resolve(RuntimeIntrinsic.SimdGetElement, Vector("i4"), [Vector("i4")], instanceOf: Vector("u1")).Lane);

    [Fact]
    public void AConversionAlsoHasTheLanesOfItsResult()
    {
        var lanes = Resolve(RuntimeIntrinsic.SimdNarrow, Vector("i2"), [Vector("i4"), Vector("i4")]);

        AssertLane("I32", false, lanes.Lane);
        AssertLane("I16", false, lanes.Result);
    }

    [Theory]
    [InlineData("i4", "bool")]
    [InlineData("bool", "i4")]
    public void AnUnsupportedElementTypeRaisesNotSupported(string from, string to)
    {
        var exceptions = new RecordingExceptions();
        var request = Request(RuntimeIntrinsic.SimdReinterpret, Vector(to), [Vector(from)], null, WasmTargetLayout.Wasm32);

        Assert.False(new SimdVectorLaneGuard(exceptions).TryResolve(request, GetCodeWriter(request.Instruction), out _));

        Assert.Equal([ManagedExceptionKind.NotSupported], exceptions.Kinds);
    }

    private static void AssertLane(string shape, bool isUnsigned, SimdLane lane) =>
        Assert.Equal((shape, isUnsigned), (lane.Shape.ToString(), lane.Unsigned));

    private static SimdVectorLanes Resolve(
        RuntimeIntrinsic intrinsic,
        CliTypeIdentity result,
        CliTypeIdentity[] parameters,
        CliTypeIdentity? instanceOf = null,
        WasmTargetLayout? target = null)
    {
        var exceptions = new RecordingExceptions();
        var request = Request(intrinsic, result, parameters, instanceOf, target ?? WasmTargetLayout.Wasm32);

        Assert.True(new SimdVectorLaneGuard(exceptions).TryResolve(request, GetCodeWriter(request.Instruction), out var lanes));
        Assert.Empty(exceptions.Kinds);
        return lanes;
    }

    private static RuntimeIntrinsicEmissionRequest Request(
        RuntimeIntrinsic intrinsic,
        CliTypeIdentity result,
        CliTypeIdentity[] parameters,
        CliTypeIdentity? instanceOf,
        WasmTargetLayout target)
    {
        var signature = MethodSignatureModel.Create(result, parameters);
        var instruction = CreateInstructionRequest(CilOperation.Call, [], maxStack: 1);
        var definition = new MethodDefinitionModel(Key(0x06000204), TypeKey, "Lowered", instanceOf is null, signature, 1);
        var method = new MethodInstanceModel(definition,
            instanceOf ?? CliTypeIdentity.Named(Assembly, "System.Runtime.Intrinsics", "Vector128", false), [], signature);
        return new(new CallEmissionRequest(instruction, method, 0, parameters.Length), intrinsic, null, target,
            CreateFunctionIndexResolver());
    }

    private static CliTypeIdentity Vector(string element) => CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(CoreLib, "System.Runtime.Intrinsics", "Vector128`1", true),
        [CliTypeIdentity.Primitive(element, CliValueKind.I4)]);

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
