// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Gives a method's body: from its compiled unit when that is still valid, or by emitting it.
internal interface IManagedBodyProvider
{
    ManagedBodyEmission Provide(ManagedBodyWorker worker, int index, ManagedBodySource source,
        InstructionModuleTarget target, IFunctionIndexResolver indices);
}
