// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IRuntimeCoreInitializer
{
    // Leaves on the stack whether this call initialized the runtime: 1 the first time in an instance, else 0.
    void Initialize(GeneratedFunctionWriterLease code, int staticDataEnd, PatchReserve reserve);
}
