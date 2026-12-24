// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmOutlinedBodyWriter
{
    // The body with each region replaced: a Tail region by the call of its function, by the function's index in
    // functions, a Kept region by itself less its dropped calls.
    WasmOutlinedBody Write(WasmBody body, IReadOnlyList<WasmOutlinePlan> plans, IReadOnlyList<int> functions);
}
