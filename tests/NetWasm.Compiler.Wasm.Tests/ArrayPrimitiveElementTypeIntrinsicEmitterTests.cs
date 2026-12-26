// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ArrayPrimitiveElementTypeIntrinsicEmitterTests
{
    private const int ArrayAddress = 512;
    private const int ElementTypeClass = 0x12;

    private static readonly (string Name, CliValueKind Kind, int ElementType)[] Primitives =
    [
        ("bool", CliValueKind.I4, 0x02), ("char", CliValueKind.I4, 0x03), ("i1", CliValueKind.I4, 0x04),
        ("u1", CliValueKind.I4, 0x05), ("i2", CliValueKind.I4, 0x06), ("u2", CliValueKind.I4, 0x07),
        ("i4", CliValueKind.I4, 0x08), ("u4", CliValueKind.I4, 0x09), ("i8", CliValueKind.I8, 0x0A),
        ("u8", CliValueKind.I8, 0x0B), ("f4", CliValueKind.F4, 0x0C), ("f8", CliValueKind.F8, 0x0D),
        ("nativeint", CliValueKind.NativeInt, 0x18), ("nativeuint", CliValueKind.NativeInt, 0x19),
    ];

    [Fact]
    public void EachPrimitiveReadsAsItsElementType()
    {
        var types = Primitives.Select((primitive, index) =>
            (Type: CliTypeIdentity.Primitive(primitive.Name, primitive.Kind), Id: 50 + index, primitive.ElementType)).ToArray();
        var arrays = types.Select(type => CliTypeIdentity.SzArray(type.Type)).ToArray();
        var ids = types.ToDictionary(type => type.Type.CanonicalName, type => type.Id);

        foreach (var type in types) Assert.Equal(type.ElementType, Read(type.Id, arrays, ids));
    }

    // A rectangular array's element counts as a vector's does, and the first of two arrays of one element decides.
    [Fact]
    public void ARectangularArraysElementIsSearchedToo()
    {
        var element = CliTypeIdentity.FromStackKind(CliValueKind.F8);

        Assert.Equal(0x0D, Read(60, [CliTypeIdentity.Array(element, 2), CliTypeIdentity.SzArray(element)],
            new() { [element.CanonicalName] = 60 }));
    }

    // An enum's element type is its underlying primitive's.
    [Fact]
    public void AnEnumReadsAsItsUnderlyingPrimitive()
    {
        var element = CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", "Color", isValueType: true)
            .WithStackStorageType(CliTypeIdentity.Primitive("u1", CliValueKind.I4));

        Assert.Equal(0x05, Read(60, [CliTypeIdentity.SzArray(element)], new() { [element.CanonicalName] = 60 }));
    }

    [Fact]
    public void AnythingElseReadsAsAClass()
    {
        var reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
        var unlaid = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var parameter = CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(method: true, 0));
        var ids = new Dictionary<string, int> { [reference.CanonicalName] = 60, [unlaid.CanonicalName] = 61 };

        Assert.Equal(ElementTypeClass, Read(60, [CliTypeIdentity.SzArray(reference), reference, parameter], ids));
        Assert.Equal(ElementTypeClass, Read(61, [CliTypeIdentity.SzArray(unlaid)], ids, without: unlaid));
        Assert.Equal(ElementTypeClass, Read(99, [CliTypeIdentity.SzArray(unlaid)], ids));
    }

    private static int Read(int elementTypeId, CliTypeIdentity[] program, Dictionary<string, int> typeIds,
        CliTypeIdentity? without = null)
    {
        var layout = new RecordingLayoutProvider
        {
            TypeIds = typeIds,
            TypesWithoutObjectLayout = without is null ? [] : [without.CanonicalName],
        };
        var receivers = new RecordingReceivers();
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayElementType, [CliValueKind.ManagedReference]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        new ArrayPrimitiveElementTypeIntrinsicEmitter(
            new ProgramTypes([.. program.Select((type, index) => (type, 200 + index))]), layout, layout, receivers,
            new KeyedDispatchEmitter(new ProgramNumberOrderer()), new NoDefinitions()).Emit(request, writer);

        Assert.Equal([request.Local(0, CliValueKind.ManagedReference)], receivers.Validated);
        var run = new WasmEvaluator(writer.ToInstructions());
        run.Write32(ArrayAddress + layout.ArrayElementTypeIdOffset, elementTypeId);
        run.SetAddress(request.Local(0, CliValueKind.ManagedReference), ArrayAddress);
        run.Run();
        return run.I32(request.Local(0, CliValueKind.I4));
    }

    private sealed class RecordingReceivers : IArrayReceiverValidator
    {
        public List<int> Validated { get; } = [];

        public void Validate(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, int receiverLocal) =>
            Validated.Add(receiverLocal);
    }

    private sealed class NoDefinitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            throw new InvalidOperationException($"The definition of '{identity.CanonicalName}' was not needed.");
    }
}
