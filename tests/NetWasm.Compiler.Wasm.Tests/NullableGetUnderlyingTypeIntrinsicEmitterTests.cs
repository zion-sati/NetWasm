// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class NullableGetUnderlyingTypeIntrinsicEmitterTests
{
    private const int TypeObject = 512;
    private const int Marker = 100_000;

    private static readonly CliTypeIdentity NullableInt = Struct("NullableInt");
    private static readonly CliTypeIdentity NullableLong = Struct("NullableLong");
    private static readonly CliTypeIdentity Other = Struct("Other");

    [Theory]
    [InlineData(40, Marker + 70)]
    [InlineData(41, Marker + 71)]
    [InlineData(42, 0)]
    [InlineData(43, 0)]
    public void ReturnsTheNullablesUnderlyingTypeOrNull(int typeId, int expected)
    {
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var wide = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        var layout = new RecordingLayoutProvider
        {
            TypeIds = new Dictionary<string, int> { [integer.CanonicalName] = 70, [wide.CanonicalName] = 71 },
        };
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ArrayElementType, [CliValueKind.ManagedReference]);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        new NullableGetUnderlyingTypeIntrinsicEmitter(
            new ProgramTypes((NullableInt, 40), (Other, 42), (NullableLong, 41)),
            new Nullables(new() { [NullableInt] = integer, [NullableLong] = wide }), layout, imports,
            new AddressInstructionEmitter(layout), new HeldTypeIds(), new KeyedDispatchEmitter(new ProgramNumberOrderer())).Emit(request, writer);

        var run = new WasmEvaluator(writer.ToInstructions())
        {
            // The type object of a type id, of the runtime type System.Type has.
            Call = (function, run) =>
            {
                Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.GetTypeObject), function);
                Assert.Equal(layout.TypeTypeId.Value, run.PopI32());
                run.PushI32(Marker + run.PopI32());
            },
        };
        run.Write32(TypeObject, typeId);
        run.SetAddress(request.Local(0, CliValueKind.ManagedReference), TypeObject);
        run.Run();
        Assert.Equal(expected, run.I32(request.Local(0, CliValueKind.ManagedReference)));
    }

    private static CliTypeIdentity Struct(string name) =>
        CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", name, isValueType: true);

    private sealed class Nullables(Dictionary<CliTypeIdentity, CliTypeIdentity> underlying) : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => underlying.GetValueOrDefault(type);
    }

    // The type object's first word holds its type id.
    private sealed class HeldTypeIds : ITypeObjectIdReader
    {
        public void Read(IWasmInstructionWriter code, int typeLocal, int typeIdLocal, OptionalFunctionIndex throwFunction)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeLocal)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeIdLocal)));
        }
    }
}
