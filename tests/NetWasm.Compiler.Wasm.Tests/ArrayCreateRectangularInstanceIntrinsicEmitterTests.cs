// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ArrayCreateRectangularInstanceIntrinsicEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void SelectsRectangularTypesByElementAndRankThroughBothAllocators(WasmTarget target)
    {
        var layout = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false);
        var wide = CliTypeIdentity.FromStackKind(CliValueKind.I8);
        // An array of references is the shared array of its rank, so string[,,] takes no case here.
        var descriptors = new Descriptors([
            new(integer, 1, 0, 16, [], null),
            new(CliTypeIdentity.SzArray(integer), 76, 0, 16, [], null),
            new(CliTypeIdentity.Array(CliTypeIdentity.GenericParameter(false, 0), 2), 66, 0, 16, [], null),
            new(CliTypeIdentity.Array(integer, 2), 77, 0, 16, [], null),
            new(CliTypeIdentity.Array(wide, 3), 88, 0, 16, [], null),
            new(CliTypeIdentity.Array(text, 3), 89, 0, 16, [], null)]);
        var roots = new RecordingRoots();
        var addresses = new RecordingAddresses();
        var exceptions = new RecordingExceptions();
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.ArrayCreateRectangularInstance,
            [CliValueKind.I4, CliValueKind.I4, CliValueKind.NativeInt, CliValueKind.I4]) with
        {
            Target = WasmTargetLayout.For(target),
        };
        var emitter = Assert.IsAssignableFrom<IRuntimeIntrinsicEmitter>(new ArrayCreateRectangularInstanceIntrinsicEmitter(
            descriptors, layout, layout, imports, roots, addresses, new RectangularArrayFailureEmitter(exceptions),
            new KeyedDispatchEmitter(new ProgramNumberOrderer()), new ProgramNumberOrderer()));
        var writer = new RecordingInstructionWriter();

        emitter.Emit(request, writer);

        var code = writer.ToInstructions();
        Assert.Same(request.Instruction, roots.Request);
        Assert.Equal([0], addresses.Constants);
        Assert.Equal([AddressOperation.EqualZero, AddressOperation.EqualZero], addresses.Operations);
        // Each type throws the failure the allocator names: out of memory, a negative length or a lower bound past the end.
        Assert.Equal(
            Enumerable.Repeat(
                new[] { ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange },
                2).SelectMany(kinds => kinds),
            exceptions.Kinds);
        Assert.Equal(2, code.Count(i => i.Opcode == WasmOpcodes.BranchTable));
        var calls = code.Where(i => i.Opcode == WasmOpcodes.Call).Select(i => i.Operand.UnsignedValue).ToArray();
        var bounded = (uint)imports.Resolve(RuntimeImportSymbol.AllocateBoundedRectangularArray, request.Instruction.Target.RuntimeImportSelection);
        var plain = (uint)imports.Resolve(RuntimeImportSymbol.AllocateRectangularArray, request.Instruction.Target.RuntimeImportSelection);
        Assert.Equal([bounded, plain, bounded, plain], calls);
        // The element's id and the rank make one 64-bit key per rectangular array type; the shift is the 32.
        Assert.Equal([32L, 9L << 32 | 2, 9L << 32 | 3],
            code.Where(i => i.Opcode == WasmOpcodes.I64Constant).Select(i => i.Operand.Signed64Value));
        Assert.Contains(code, i => i.Opcode == WasmOpcodes.I32Constant && i.Operand.SignedValue == 77);
        Assert.Contains(code, i => i.Opcode == WasmOpcodes.I32Constant && i.Operand.SignedValue == 88);
        Assert.DoesNotContain(code, i => i.Opcode == WasmOpcodes.I32Constant && i.Operand.SignedValue is 76 or 66 or 89);
        // Each type's two allocator calls, then its failure read.
        Assert.Equal(6, code.Count(i => i.Opcode == WasmOpcodes.LocalGet &&
            i.Operand.UnsignedValue == (uint)request.Local(2, CliValueKind.NativeInt)));
        Assert.Equal(2, code.Count(i => i.Opcode == WasmOpcodes.LocalGet &&
            i.Operand.UnsignedValue == (uint)request.Local(3, CliValueKind.I4)));
    }

    private sealed class Descriptors(ImmutableArray<ConstructedTypeDescriptorLayout> constructed) : ITypeDescriptorSource
    {
        public ImmutableArray<TypeDescriptorLayout> TypeDescriptors => [];
        public ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors => [];
        public ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors => constructed;
    }

    private sealed class RecordingRoots : IRootPublicationEmitter
    {
        public InstructionEmissionRequest? Request { get; private set; }

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false)
        {
            Assert.False(constructorCall);
            Request = request;
        }
    }

    private sealed class RecordingAddresses : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<int> Constants { get; } = [];
        public List<AddressOperation> Operations { get; } = [];

        public void Emit(IWasmInstructionWriter code, int constant) => Constants.Add(constant);
        public void Emit(IWasmInstructionWriter code, AddressOperation operation) => Operations.Add(operation);
    }

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];
        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) => Kinds.Add(kind);
    }
}
