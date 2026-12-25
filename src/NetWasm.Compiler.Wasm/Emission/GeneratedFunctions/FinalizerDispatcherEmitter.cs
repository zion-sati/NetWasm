// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using System;
using System.Linq;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// The object's type id picks its finalizer, searched among the finalizable types' ids. An exception that leaves a
// finalizer ends the program there, as one on .NET's finalizer thread does.
internal sealed class FinalizerDispatcherEmitter(
    ITargetLayout layouts,
    IGeneratedFunctionWriterFactory writers,
    IKeyedDispatchEmitter keyedDispatch,
    IUnhandledExceptionBoundaryEmitter unhandledExceptions) : IFinalizerDispatcherEmitter
{
    private const int ObjectParameter = 0;
    private const int TypeIdParameter = 1;
    private const int FirstLocal = 2;

    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));
    private readonly IKeyedDispatchEmitter _keyedDispatch =
        keyedDispatch ?? throw new ArgumentNullException(nameof(keyedDispatch));
    private readonly IUnhandledExceptionBoundaryEmitter _unhandledExceptions =
        unhandledExceptions ?? throw new ArgumentNullException(nameof(unhandledExceptions));

    public byte[] Emit(
        FinalizerDispatchPlan[] finalizableTypes,
        RuntimeImportSelection runtimeImports,
        IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(finalizableTypes);
        ArgumentNullException.ThrowIfNull(functionIndices);
        var code = _writers.Create();
        WasmLocalDeclarationWriter.Write(
            code.Bytes, finalizableTypes.Length == 0 ? [] : UnhandledExceptionBoundary.LocalKinds, _layouts.Target);
        if (finalizableTypes.Length != 0)
        {
            _unhandledExceptions.Emit(
                code.Instructions,
                new(runtimeImports, FirstLocal, CliValueKind.Void, ResultLocal: 0, WithinProgram: true),
                () => EmitCalls(code.Instructions, finalizableTypes, functionIndices));
        }
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }

    private void EmitCalls(
        IWasmInstructionWriter code, FinalizerDispatchPlan[] finalizableTypes, IFunctionIndexResolver functionIndices) =>
        _keyedDispatch.Emit(code, KeyedDispatch.Of(
            TypeIdParameter,
            wide: false,
            finalizableTypes.Select(descriptor => ((long)descriptor.TypeId, (Action)(() =>
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(ObjectParameter)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(descriptor.Finalizer))));
            }))),
            () => { }));
}
