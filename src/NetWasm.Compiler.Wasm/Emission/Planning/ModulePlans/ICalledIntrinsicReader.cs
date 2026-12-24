// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// Reads the runtime intrinsics the program calls.
internal interface ICalledIntrinsicReader
{
    ImmutableHashSet<RuntimeIntrinsic> Read(ImmutableArray<StructuredMethodEmission> methodEmissions);
}
