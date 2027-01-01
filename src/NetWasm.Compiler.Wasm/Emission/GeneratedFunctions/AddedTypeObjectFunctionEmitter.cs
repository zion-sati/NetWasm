// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class AddedTypeObjectFunctionEmitter(ITypeObjectRegistrationEmitter registrations, IGeneratedFunctionWriterFactory writers) : IAddedTypeObjectFunctionEmitter
{
    private readonly ITypeObjectRegistrationEmitter _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public byte[] Emit(AddedTypeRegistrations added, RuntimeImportSelection imports)
    {
        ArgumentNullException.ThrowIfNull(added);
        var code = _writers.Create();
        code.Bytes.Write([0]);
        _registrations.Emit(code.Instructions, added.Objects, imports);
        if (added.SharedArrays is { } table) _registrations.Emit(code.Instructions, table, imports);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();
    }
}
