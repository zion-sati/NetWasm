// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class AddedTypeObjectFunctionEmitter(ITypeObjectRegistrationEmitter registrations, IGeneratedFunctionWriterFactory writers) : IAddedTypeObjectFunctionEmitter
{
    private readonly ITypeObjectRegistrationEmitter _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public byte[] Emit(ImmutableArray<TypeObjectRun> runs, RuntimeImportSelection imports)
    {
        var code = _writers.Create();
        code.Bytes.Write([0]);
        _registrations.Emit(code.Instructions, runs, imports);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }
}
