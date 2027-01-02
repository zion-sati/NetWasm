// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface ITypeObjectRegistrationEmitter
{
    // Makes the static Type objects of the runs the objects of the types they name, which the runtime knows by then.
    void Emit(IWasmInstructionWriter code, ImmutableArray<TypeObjectRun> runs, RuntimeImportSelection imports);

    // Has the runtime take the table of what shared arrays convert to, in place of one it has.
    void Emit(IWasmInstructionWriter code, SharedArrayTargetTable table, RuntimeImportSelection imports);
}
