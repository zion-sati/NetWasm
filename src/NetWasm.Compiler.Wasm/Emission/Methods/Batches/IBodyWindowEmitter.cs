// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Emits a window's bodies on the workers, with the work alongside them when there is any.
internal interface IBodyWindowEmitter
{
    void Emit(EmittedWindow window, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit, Action? alongside);
}
