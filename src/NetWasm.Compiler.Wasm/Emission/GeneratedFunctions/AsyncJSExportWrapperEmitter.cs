// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// An exported asynchronous method as the host calls it: the runtime initialized, the parameters converted, the method
// called, and the handle of the task it returned given back.
internal sealed class AsyncJSExportWrapperEmitter(
    ITargetLayout layouts,
    IGeneratedFunctionWriterFactory writers,
    IEntryRuntimeInitializer runtimeInitialization,
    IStaticInitializationEmitter staticInitialization,
    IAsyncExportFramePlanner frames,
    IAsyncExportUnwindEmitter unwinding,
    IAsyncExportParameterEmitter parameters,
    IAsyncExportCallEmitter calls,
    IJavaScriptValueFrameEmitter valueFrames,
    IAsyncExportHandleEmitter handles,
    IFinalizerSafepointEmitter safepoints) : IAsyncJSExportWrapperEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly IEntryRuntimeInitializer _runtimeInitialization =
        runtimeInitialization ?? throw new ArgumentNullException(nameof(runtimeInitialization));
    private readonly IStaticInitializationEmitter _staticInitialization =
        staticInitialization ?? throw new ArgumentNullException(nameof(staticInitialization));
    private readonly IAsyncExportFramePlanner _frames = frames ?? throw new ArgumentNullException(nameof(frames));
    private readonly IAsyncExportUnwindEmitter _unwinding = unwinding ?? throw new ArgumentNullException(nameof(unwinding));
    private readonly IAsyncExportParameterEmitter _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    private readonly IAsyncExportCallEmitter _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IJavaScriptValueFrameEmitter _valueFrames = valueFrames ?? throw new ArgumentNullException(nameof(valueFrames));
    private readonly IAsyncExportHandleEmitter _handles = handles ?? throw new ArgumentNullException(nameof(handles));
    private readonly IFinalizerSafepointEmitter _safepoints = safepoints ?? throw new ArgumentNullException(nameof(safepoints));

    public byte[] Emit(
        MethodDefinitionModel method,
        JavaScriptAsyncMethodBinding binding,
        RuntimeInitializationPlan initialization,
        bool hasFinalizers,
        IFunctionIndexResolver functionIndices,
        EntityKey? argumentFactory = null,
        InteropImportPlan? interopImports = null)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(initialization);
        ArgumentNullException.ThrowIfNull(functionIndices);
        var runtimeImports = initialization.RuntimeImportSelection;
        var export = new AsyncExport(method, binding, runtimeImports, argumentFactory, interopImports);
        var frame = _frames.Plan(export);
        var lease = _writers.Create();
        var code = lease.Instructions;
        WasmLocalDeclarationWriter.Write(lease.Bytes, frame.Locals, _layouts.Target);
        _runtimeInitialization.Initialize(lease, initialization);
        _unwinding.Emit(code, export, frame, () =>
        {
            _parameters.Emit(code, export, frame, functionIndices.ManagedThrowFunction);
            _staticInitialization.Emit(new(method.DeclaringType, null, Lookups.Of(initialization.StaticInitializerGuards), IsMethodInvocation: true),
                code, functionIndices);
            _calls.Emit(code, export, frame, functionIndices);
            if (frame.Converted is not null)
                _valueFrames.Emit(code, new JavaScriptValueFrameLeave(frame.ConvertedFrameLocal));
        });
        _handles.Emit(code, frame, runtimeImports, functionIndices.ManagedThrowFunction);
        if (hasFinalizers)
            _safepoints.Emit(code, initialization);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.HandleLocal)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return lease.Snapshots.Read();
    }
}
