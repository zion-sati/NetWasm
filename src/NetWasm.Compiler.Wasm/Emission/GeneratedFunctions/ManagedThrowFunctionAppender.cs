// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Methods throw by calling these functions, so no ordinary method holds a throw
// instruction. managed.throw begins a fresh dispatch; managed.rethrow keeps the stack
// trace an ExceptionDispatchInfo captured. A failed check passes managed.throw its
// exception kind's tag instead of an object; managed.throw calls the kind's getter
// in CoreLib's RuntimeExceptionHelpers and throws the exception it returns.
internal sealed class ManagedThrowFunctionAppender(
    IGeneratedFunctionWriterFactory writers,
    IRuntimeImportResolver runtimeImports,
    IExceptionGetterFinder getters,
    IExceptionGetterDispatchEmitter dispatch) : IManagedThrowFunctionAppender
{
    private readonly IGeneratedFunctionWriterFactory _writers = writers ??
        throw new ArgumentNullException(nameof(writers));
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ??
        throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IExceptionGetterFinder _getters = getters ??
        throw new ArgumentNullException(nameof(getters));
    private readonly IExceptionGetterDispatchEmitter _dispatch = dispatch ??
        throw new ArgumentNullException(nameof(dispatch));

    public void Append(
        IList<WasmFunctionDefinition> functions,
        OptionalFunctionIndex throwFunctionIndex,
        OptionalFunctionIndex rethrowFunctionIndex,
        ImmutableArray<ManagedDefinitionEmission> methods,
        IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(functionIndices);
        if (throwFunctionIndex.IsPresent)
        {
            functions.Add(Create("managed.throw", RuntimeImportSymbol.BeginThrow, _getters.Find(methods, functionIndices)));
        }
        if (rethrowFunctionIndex.IsPresent)
        {
            functions.Add(Create("managed.rethrow", RuntimeImportSymbol.BeginRethrow, ImmutableDictionary<int, int>.Empty));
        }
    }

    private WasmFunctionDefinition Create(string name, RuntimeImportSymbol begin, IReadOnlyDictionary<int, int> getters)
    {
        var code = _writers.Create();
        code.Bytes.Write([0]);
        if (getters.Count != 0) _dispatch.Emit(code.Instructions, getters);
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(0)));
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(begin))));
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(0)));
        code.Instructions.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Throw,
            WasmInstructionOperand.Unsigned(0)));
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return new(
            name,
            WasmFunctionType.Create(
                CliValueKind.Void,
                CliValueKind.ManagedReference),
            code.Snapshots.Read())
        {
            IsNoInlining = true,
        };
    }
}
