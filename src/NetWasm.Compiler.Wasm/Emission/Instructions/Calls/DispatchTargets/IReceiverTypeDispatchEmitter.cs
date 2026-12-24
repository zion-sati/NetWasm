// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IReceiverTypeDispatchEmitter
{
    // Runs the target of the case whose run holds the receiver's type id; an id in no run takes the fallback, or throws
    // when there is none.
    void Emit(DispatchCall call, ImmutableArray<VirtualDispatchCase> cases, DispatchTargetModel? fallback,
        IWasmInstructionWriter code, IFunctionIndexResolver functionIndices);
}
