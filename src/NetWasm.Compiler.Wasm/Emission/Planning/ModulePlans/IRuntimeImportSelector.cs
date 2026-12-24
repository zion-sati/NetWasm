// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Selects the runtime functions the module imports.
internal interface IRuntimeImportSelector
{
    RuntimeImportSelection Select(
        WasmEmissionRequest request, FinalizationPlan finalization, IReadOnlySet<RuntimeIntrinsic> calledIntrinsics);
}
