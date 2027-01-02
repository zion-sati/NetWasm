// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

internal interface IBlockFrameAddressPlanner
{
    BlockFrameAddressPlan Plan(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots, FilterEnvironmentLayout filterEnvironment);
}
