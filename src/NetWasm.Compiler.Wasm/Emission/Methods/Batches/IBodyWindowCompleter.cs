// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Completes an emitted window: its logs are replayed in order and the layouts its workers added are published. Its first
// failure is thrown after the logs up to it.
internal interface IBodyWindowCompleter
{
    ManagedBodyEmission[] Complete(EmittedWindow window);
}
