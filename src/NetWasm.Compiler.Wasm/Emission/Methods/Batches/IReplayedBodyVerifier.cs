// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Under verification with the early cutoff applying, requires a method emitted against the last compile's answers to
// get the body emission gave it.
internal interface IReplayedBodyVerifier
{
    void Verify(ManagedBodyWorker worker, int index, ManagedBodySource source, ManagedBodyEmission emitted);
}
