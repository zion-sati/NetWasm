// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Tests.Evaluation;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StructFieldMethodCallEmitterTests
{
    [Fact]
    public void RejectsMissingInputs()
    {
        var emitter = new StructFieldMethodCallEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(WasmTarget.Wasm32)));
        var functions = ComparedValues.Request(WasmTarget.Wasm32, []).FunctionIndices;
        var method = ComparedValues.Asking(EmitterTestSupport.EntryKey);
        var writer = new EmitterTestSupport.RecordingInstructionWriter();

        Assert.Throws<ArgumentNullException>(() => new StructFieldMethodCallEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, functions, method, []));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(writer, null!, method, []));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(writer, functions, null!, []));
    }
}
