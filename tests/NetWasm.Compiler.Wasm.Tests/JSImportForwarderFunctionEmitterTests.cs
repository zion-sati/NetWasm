// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class JSImportForwarderFunctionEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, 2, 3, 2)]
    [InlineData(WasmTarget.Wasm64, 4, 3, 2)]
    public void CopiesParametersIntoStackSlotsInvokesTheImportAndReturnsItsResult(
        WasmTarget target,
        int referenceSlot,
        int scalarSlot,
        int resultSlot)
    {
        var program = new FakeProgram();
        var import = Import(program, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4);
        var invocations = new RecordingInvocationEmitter();
        var moduleTarget = CreateInstructionModuleTarget(program);
        var functionIndices = CreateFunctionIndexResolver(program);

        var body = Emitter(target, invocations).Emit(import, moduleTarget, functionIndices);

        var invocation = Assert.Single(invocations.Invocations);
        Assert.Same(import, invocation.Method);
        Assert.Equal([CliValueKind.ManagedReference, CliValueKind.I4], invocation.Stack);
        Assert.Equal(0, invocation.ArgumentBase);
        Assert.Equal(2, invocation.Consumed);
        Assert.Same(moduleTarget, invocation.Target);
        Assert.Same(functionIndices, invocations.FunctionIndices);
        var context = invocation.Context;
        Assert.Equal(2, context.StackLocals.SlotCount);
        Assert.Equal(context.StackLocals.End, context.ObjectTemporary);
        Assert.True(context.InteropDescriptor > context.ObjectTemporary);
        Assert.Equal(context.InteropDescriptor + 1, context.InteropResult);
        Assert.Equal(context.InteropResult + 1, context.InteropHandle);
        Assert.Equal(moduleTarget.RuntimeImportSelection, context.RuntimeImportSelection);
        Assert.Equal(
            [
                WasmOpcodes.LocalGet, 0, WasmOpcodes.LocalSet, (byte)referenceSlot,
                WasmOpcodes.LocalGet, 1, WasmOpcodes.LocalSet, (byte)scalarSlot,
                WasmOpcodes.Unreachable,
                WasmOpcodes.LocalGet, (byte)resultSlot,
                WasmOpcodes.End,
            ],
            body[^12..]);
    }

    [Fact]
    public void VoidImportsReturnNothingAfterTheInvocation()
    {
        var program = new FakeProgram();
        var import = Import(program, CliValueKind.Void, CliValueKind.I4);

        var body = Emitter(WasmTarget.Wasm32, new RecordingInvocationEmitter()).Emit(
            import,
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Equal(
            [WasmOpcodes.LocalGet, 0, WasmOpcodes.LocalSet, 1, WasmOpcodes.Unreachable, WasmOpcodes.End],
            body[^6..]);
    }

    [Fact]
    public void ParameterlessImportsKeepOneStackSlotForTheResult()
    {
        var program = new FakeProgram();
        var invocations = new RecordingInvocationEmitter();

        var body = Emitter(WasmTarget.Wasm32, invocations).Emit(
            Import(program, CliValueKind.I4),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        var invocation = Assert.Single(invocations.Invocations);
        Assert.Empty(invocation.Stack);
        Assert.Equal(0, invocation.Consumed);
        Assert.Equal(1, invocation.Context.StackLocals.SlotCount);
        Assert.Equal([WasmOpcodes.Unreachable, WasmOpcodes.LocalGet, 0, WasmOpcodes.End], body[^4..]);
    }

    // Two structs passed by their fields are stored into the scratch frame one after the other: the first at the frame's
    // address, the second at an offset added to it, in the target's address width.
    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Constant, WasmOpcodes.I32Add)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Constant, WasmOpcodes.I64Add)]
    public void StructsPassedByTheirFieldsTakeTheirPlacesInTheScratchFrame(WasmTarget target, byte constant, byte add)
    {
        var program = new FakeProgram();
        var point = CliTypeIdentity.Named(Assembly, "Test", "Point", isValueType: true);
        var definition = program.GetMethod(EntryKey) with
        {
            Signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [point, point]),
            JSImport = new("resolve", "tests"),
        };
        var import = new MethodInstanceModel(definition, CliTypeIdentity.Named(Assembly, "Test", "Host", isValueType: false), [],
            definition.Signature);
        var shape = new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape(point,
            [new(0, 4, CliTypeIdentity.FromStackKind(CliValueKind.I4), CliValueKind.I4)], 4);

        var body = Emitter(target, new RecordingInvocationEmitter(), new OneShape(point, shape))
            .Emit(import, CreateInstructionModuleTarget(program), CreateFunctionIndexResolver(program));

        // The second struct's place: the frame's address plus 4.
        Assert.True(body.AsSpan().IndexOf(new byte[] { constant, 4, add }) >= 0);
    }

    private static IJSImportForwarderFunctionEmitter Emitter(
        WasmTarget target,
        IJSImportInvocationEmitter invocations,
        NetWasm.Compiler.Wasm.Emission.StructResults.IStructResultClassifier? classifier = null) =>
        Assert.IsAssignableFrom<IJSImportForwarderFunctionEmitter>(new JSImportForwarderFunctionEmitter(
            new RecordingLayoutProvider(WasmTargetLayout.For(target)),
            invocations,
            new GeneratedFunctionWriterFactory(),
            classifier ?? new NetWasm.Compiler.Wasm.Emission.StructResults.NullStructResultClassifier(),
            new RecordingLayoutProvider(WasmTargetLayout.For(target)),
            WasmRuntimeImports.CreateCatalog()));

    private sealed class OneShape(CliTypeIdentity type, NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape shape) :
        NetWasm.Compiler.Wasm.Emission.StructResults.IStructResultClassifier
    {
        public NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape? Classify(CliTypeIdentity candidate) =>
            candidate == type ? shape : null;
    }

    private static MethodInstanceModel Import(
        FakeProgram program,
        CliValueKind result,
        params CliValueKind[] parameters)
    {
        var definition = program.GetMethod(EntryKey) with
        {
            Signature = MethodSignatureModel.Create(result, parameters),
            JSImport = new("resolve", "tests"),
        };
        return new(
            definition,
            CliTypeIdentity.Named(Assembly, "Test", "Host", isValueType: false),
            [],
            definition.Signature);
    }

    // Writes one marker instruction so tests can locate the invocation in the body.
    private sealed class RecordingInvocationEmitter : IJSImportInvocationEmitter
    {
        public List<JSImportInvocation> Invocations { get; } = [];
        public IFunctionIndexResolver? FunctionIndices { get; private set; }

        public void Emit(
            JSImportInvocation invocation,
            IWasmInstructionWriter code,
            IFunctionIndexResolver functionIndices)
        {
            Invocations.Add(invocation with { Stack = [.. invocation.Stack] });
            FunctionIndices = functionIndices;
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        }
    }
}
