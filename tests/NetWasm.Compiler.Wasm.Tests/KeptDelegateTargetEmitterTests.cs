// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static DelegateEmitterTestSupport;
using static EmitterTestSupport;

public sealed class KeptDelegateTargetEmitterTests
{
    private const int DelegateLocal = 9, ResultLocal = 5;

    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Load, WasmOpcodes.I32EqualZero, 2u)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Load, WasmOpcodes.I64EqualZero, 3u)]
    public void ADelegateCallsTheFunctionItHoldsWithItsTargetIfItHasOne(WasmTarget width, byte load, byte isNull, uint alignment)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(width));
        var types = new ManagedMethodFunctionTypeResolver();
        var invoke = CreateInvoke(CallbackType(), MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I8));
        var code = new RecordingInstructionWriter();

        Emitter(layouts, types).Emit(code, Dispatch(invoke, new KeptDelegateTargetTypeReader(types, new NullStructResultClassifier()).Read([invoke], PatchReserve.HotReload)), CreateResolver(CallbackType()));

        WasmInstruction[] target = [LocalGet(DelegateLocal), WasmInstruction.WithOperand(load, WasmInstructionOperand.Memory(alignment, (uint)layouts.DelegateTargetOffset))];
        WasmInstruction[] Called(uint type) =>
        [
            LocalGet(1), LocalGet(DelegateLocal), WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, (uint)layouts.DelegateMethodIdOffset)),
            WasmInstruction.WithOperand(WasmOpcodes.CallIndirect, WasmInstructionOperand.PrefixedPair(type, 0)), LocalSet(ResultLocal),
        ];
        Assert.Equal(
        [
            .. target, WasmInstruction.NoOperand(isNull),
            WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)), .. Called(1),
            WasmInstruction.NoOperand(WasmOpcodes.Else), .. target, .. Called(0), WasmInstruction.NoOperand(WasmOpcodes.End),
        ], code.ToInstructions());
    }

    [Fact]
    public void AStructIsReturnedInTheInvokesBuffer()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var types = new ManagedMethodFunctionTypeResolver();
        var invoke = CreateInvoke(CallbackType(), MethodSignatureModel.Create(CliTypeIdentity.Named(Assembly, "Test", "Pair", isValueType: true)));
        var code = new RecordingInstructionWriter();

        Emitter(layouts, types).Emit(code, Dispatch(invoke, new KeptDelegateTargetTypeReader(types, new NullStructResultClassifier()).Read([invoke], PatchReserve.HotReload)), CreateResolver(CallbackType()));

        var instructions = code.ToInstructions();
        Assert.Equal(2, instructions.Count(instruction => instruction == LocalGet(0)));
        Assert.DoesNotContain(instructions, static instruction => instruction.Opcode == WasmOpcodes.LocalSet);
    }

    [Fact]
    public void AProgramThatTakesNoEditsHasNoSuchDelegate()
    {
        var types = new ManagedMethodFunctionTypeResolver();
        var invoke = CreateInvoke(CallbackType(), MethodSignatureModel.Create(CliValueKind.Void));
        var none = new KeptDelegateTargetTypeReader(types, new NullStructResultClassifier()).Read([invoke], PatchReserve.None);
        var code = new RecordingInstructionWriter();

        Emitter(new(WasmTargetLayout.Wasm32), types).Emit(code, Dispatch(invoke, none), CreateResolver(CallbackType()));

        Assert.Empty(none);
        Assert.Equal([WasmInstruction.NoOperand(WasmOpcodes.Unreachable)], code.ToInstructions());
    }

    [Fact]
    public void InvokesOfOneShapeShareTheirTypes()
    {
        var types = new ManagedMethodFunctionTypeResolver();
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var other = CreateInvoke(CliTypeIdentity.Named(Assembly, "Test", "Other", isValueType: false), signature);

        var read = new KeptDelegateTargetTypeReader(types, new NullStructResultClassifier()).Read([CreateInvoke(CallbackType(), signature), other], PatchReserve.HotReload);

        Assert.Equal(2, read.Length);
        Assert.True(read[0].SameAs(WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4)));
        Assert.True(read[1].SameAs(WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4)));
    }

    [Fact]
    public void NeedsItsServices()
    {
        var (layouts, types, results) = (new RecordingLayoutProvider(), new ManagedMethodFunctionTypeResolver(), new NullStructResultClassifier());
        var inner = new UnreachableEmitter();
        Assert.Throws<ArgumentNullException>("inner", () => new KeptDelegateTargetEmitter(null!, layouts, layouts, types, results));
        Assert.Throws<ArgumentNullException>("layouts", () => new KeptDelegateTargetEmitter(inner, null!, layouts, types, results));
        Assert.Throws<ArgumentNullException>("objects", () => new KeptDelegateTargetEmitter(inner, layouts, null!, types, results));
        Assert.Throws<ArgumentNullException>("functionTypes", () => new KeptDelegateTargetEmitter(inner, layouts, layouts, null!, results));
        Assert.Throws<ArgumentNullException>("structResults", () => new KeptDelegateTargetEmitter(inner, layouts, layouts, types, null!));
        Assert.Throws<ArgumentNullException>("functionTypes", () => new KeptDelegateTargetTypeReader(null!, results));
        Assert.Throws<ArgumentNullException>("structResults", () => new KeptDelegateTargetTypeReader(types, null!));
        Assert.Throws<ArgumentNullException>("exceptions", () => new UnlistedDelegateTargetThrowEmitter(null!));
    }

    private static KeptDelegateTargetEmitter Emitter(RecordingLayoutProvider layouts, ManagedMethodFunctionTypeResolver types) =>
        new(new UnreachableEmitter(), layouts, layouts, types, new NullStructResultClassifier());

    private static DelegateDispatch Dispatch(MethodInstanceModel invoke, ImmutableArray<WasmFunctionType> types) =>
        new(invoke, new([], Lookups.NoEntries<string, StaticInitializerGuard>()) { KeptTargetTypes = KeptTargetTypes.First(types) }, DelegateLocal, ResultLocal, 6, 7);

    private sealed class UnreachableEmitter : IUnlistedDelegateTargetEmitter
    {
        public void Emit(IWasmInstructionWriter code, DelegateDispatch dispatch, IFunctionIndexResolver functionIndices) =>
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }
}
