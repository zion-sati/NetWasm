// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// An engine runs the function when it instantiates the module, so a host has nothing to call first.
internal sealed class StartFunctionAppender(IGeneratedFunctionWriterFactory writers) : IStartFunctionAppender
{
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public int? Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        IReadOnlyList<EntityKey> moduleInitializers,
        IReadOnlyDictionary<string, StaticInitializerGuard> guards)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentNullException.ThrowIfNull(moduleInitializers);
        ArgumentNullException.ThrowIfNull(guards);
        if (moduleInitializers.Count == 0) return null;
        var output = _writers.Create();
        output.Bytes.Write([0]);
        foreach (var initializer in moduleInitializers)
        {
            // An initializer whose values the static data holds has nothing to run.
            if (!guards.TryGetValue(StaticInitializerGuard.KeyFor(initializer), out var guard)) continue;
            output.Instructions.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)guard.FunctionIndex.Value)));
        }
        output.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        functions.Add(new("module.start", WasmFunctionType.Create(CliValueKind.Void), output.Snapshots.Read()));
        return importCount + functions.Count - 1;
    }
}
