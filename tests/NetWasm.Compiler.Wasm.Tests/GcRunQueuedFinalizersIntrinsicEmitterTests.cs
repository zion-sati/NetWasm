// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class GcRunQueuedFinalizersIntrinsicEmitterTests
{
    // With finalizable types, the intrinsic calls the runtime's finalizer safepoint.
    [Fact]
    public void EmitCallsTheFinalizerSafepoint()
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var emitter = RuntimeIntrinsicEmitterTestFactory.Create(RuntimeIntrinsic.GcRunQueuedFinalizers, runtimeImports);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.GcRunQueuedFinalizers, []);
        var writer = new RecordingWriter();

        emitter.Emit(request, writer);

        var call = Assert.Single(writer.Instructions);
        Assert.Equal(WasmOpcodes.Call, call.Opcode);
        Assert.Equal(
            (uint)runtimeImports.Resolve(
                RuntimeImportSymbol.FinalizerSafepoint,
                request.Instruction.Target.RuntimeImportSelection),
            call.Operand!.UnsignedValue);
    }

    // Without one, nothing can be queued.
    [Fact]
    public void EmitWritesNothingWhenNoFinalizableTypeExists()
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var emitter = RuntimeIntrinsicEmitterTestFactory.Create(RuntimeIntrinsic.GcRunQueuedFinalizers, runtimeImports);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.GcRunQueuedFinalizers, []);
        request = request with
        {
            Call = request.Call with
            {
                Instruction = request.Instruction with
                {
                    Target = request.Instruction.Target with
                    {
                        RuntimeImportSelection = request.Instruction.Target.RuntimeImportSelection with
                        {
                            IncludeFinalization = false,
                        },
                    },
                },
            },
        };
        var writer = new RecordingWriter();

        emitter.Emit(request, writer);

        Assert.Empty(writer.Instructions);
    }

    private sealed class RecordingWriter : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];

        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
