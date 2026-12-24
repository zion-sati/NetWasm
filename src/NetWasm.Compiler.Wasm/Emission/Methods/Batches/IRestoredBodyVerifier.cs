// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Requires a body restored from its compiled unit to be the one emission writes.
internal interface IRestoredBodyVerifier
{
    void Verify(string identity, ManagedBodyEmission restored, ManagedBodyEmission emitted);
}
