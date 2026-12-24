// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Finds the Invoke of each delegate type the program refers to, one per type in the types' order.
internal interface IDelegateInvokeFinder
{
    ImmutableArray<MethodInstanceModel> Find(WasmEmissionRequest request);
}
