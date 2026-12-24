// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Methods.Batches;

// Emits a number of bodies a window at a time, consuming them in order.
internal interface IBodyWindowRunner
{
    void Run(int count, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit, Action<int, ManagedBodyEmission> consume,
        Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare);
}
