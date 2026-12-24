// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Orders the managed methods the module defines, each of which must be unique.
internal interface IManagedDefinitionOrderer
{
    ManagedDefinitionOrder Order(WasmEmissionRequest request, ImmutableArray<StructuredMethodEmission> methodEmissions);
}
