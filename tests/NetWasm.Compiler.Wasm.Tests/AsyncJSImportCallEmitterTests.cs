// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class AsyncJSImportCallEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, JavaScriptAsyncReturnKind.Task, 0)]
    [InlineData(WasmTarget.Wasm64, JavaScriptAsyncReturnKind.Task, 0)]
    [InlineData(WasmTarget.Wasm32, JavaScriptAsyncReturnKind.ValueTask, 0)]
    [InlineData(WasmTarget.Wasm32, JavaScriptAsyncReturnKind.ValueTask, 4)]
    [InlineData(WasmTarget.Wasm64, JavaScriptAsyncReturnKind.ValueTask, 4)]
    [InlineData(WasmTarget.Wasm32, JavaScriptAsyncReturnKind.Task, 0, true)]
    public void EmitsTaskAndValueTaskCallsForEachTargetWidth(
        WasmTarget target,
        JavaScriptAsyncReturnKind returnKind,
        int temporaryOffset,
        bool callback = false)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var valueTaskType = CliTypeIdentity.Named(
            Assembly,
            "System.Threading.Tasks",
            "ValueTask`1",
            isValueType: true,
            CliValueKind.ValueType);
        var definition = program.GetMethod(EntryKey) with
        {
            Signature = returnKind == JavaScriptAsyncReturnKind.Task
                ? MethodSignatureModel.Create(CliValueKind.ManagedReference, CliValueKind.I4)
                : MethodSignatureModel.Create(
                    valueTaskType,
                    CliTypeIdentity.FromStackKind(CliValueKind.I4)),
        };
        var method = new MethodInstanceModel(
            definition,
            CliTypeIdentity.Named(Assembly, "Test", "Imports", isValueType: false),
            [],
            definition.Signature);
        var taskType = CliTypeIdentity.Named(
            Assembly,
            "System.Threading.Tasks",
            "Task`1",
            isValueType: false);
        var binding = new JavaScriptAsyncMethodBinding(
            EntryKey,
            new(returnKind, CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            taskType,
            method,
            method,
            method);
        if (returnKind == JavaScriptAsyncReturnKind.ValueTask)
        {
            var field = program.GetField(InstanceFieldKey);
            binding = binding with
            {
                ValueTaskTaskField = new FieldInstanceModel(
                    field,
                    valueTaskType,
                    taskType),
            };
        }
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(
                16,
                [],
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, temporaryOffset),
                []),
        };
        var instruction = CreateInstructionRequest(
            CilOperation.Call,
            [CliValueKind.I4],
            new CilOperand.Entity(EntryKey),
            context) with
        {
            Target = CreateInstructionModuleTarget(program) with
            {
                JavaScriptAsyncBindings =
                    ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty.Add(
                        EntryKey,
                        binding),
                // A callback argument's handle passes to JavaScript instead of through the argument emitter.
                HostCallbacks = callback
                    ? ImmutableDictionary<(EntityKey, int), HostCallbackDeclaration>.Empty.Add(
                        (EntryKey, 0), new HostCallbackDeclaration(EntryKey, 0, method, "callback"))
                    : ImmutableDictionary<(EntityKey, int), HostCallbackDeclaration>.Empty,
            },
        };
        var arguments = new RecordingArgumentEmitter();
        var transferred = new RecordingTransferredCallbackEmitter();
        ICallEmitter emitter = new[]
        {
            new AsyncJSImportCallEmitter(
                layouts,
                layouts,
                layouts,
                layouts,
                WasmRuntimeImports.CreateCatalog(),
                arguments,
                transferred,
                new ImplicitExceptionEmitter(layouts),
                new ObjectAllocationCallEmitter(new AddressInstructionEmitter(layouts), new RuntimeImportCallEmitter(WasmRuntimeImports.CreateCatalog()))),
        }.Cast<ICallEmitter>().Single();
        var code = new RecordingInstructionWriter();

        emitter.Emit(
            new CallEmissionRequest(instruction, method, 0, 1),
            code,
            CreateFunctionIndexResolver(
                program,
                new FunctionIndexMap([], [], [],
                    ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(EntryKey, new(40)))));

        Assert.Equal(!callback, arguments.Called);
        Assert.Equal(callback ? 1 : 0, transferred.Count);
        Assert.Equal(
            returnKind == JavaScriptAsyncReturnKind.Task
                ? CliValueKind.ManagedReference
                : CliValueKind.ValueType,
            Assert.Single(instruction.Stack));
        Assert.Contains(code.ToInstructions(), emitted =>
            emitted.Opcode == WasmOpcodes.Call && emitted.Operand.UnsignedValue == 40);
    }

    private sealed class RecordingTransferredCallbackEmitter : ITransferredHostCallbackEmitter
    {
        public int Count { get; private set; }

        public void Emit(IWasmInstructionWriter code, int delegateLocal) => Count++;
    }

    private sealed class RecordingArgumentEmitter : IJavaScriptImportArgumentEmitter
    {
        public bool Called { get; private set; }

        public void Emit(
            IWasmInstructionWriter code,
            CliTypeIdentity type,
            int local,
            InteropImportPlan interop) => Called = true;
    }
}
