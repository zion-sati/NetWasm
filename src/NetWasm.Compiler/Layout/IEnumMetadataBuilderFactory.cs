// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

internal interface IEnumMetadataBuilderFactory
{
    // Lays out the state's pending enums, whose names the state has as strings.
    IEnumMetadataBuilder Create(ManagedStaticDataBuildState state, IStaticDataAllocator allocator, WasmTargetLayout target);
}
