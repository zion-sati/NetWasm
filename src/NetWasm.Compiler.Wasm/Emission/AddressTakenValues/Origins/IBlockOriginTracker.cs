// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

internal interface IBlockOriginTracker
{
    // Records in the scan what a block's instructions do with the addresses of the tracked locals.
    void Track(AddressOriginScan scan, AddressTakenPromotionRequest request, StructuredBlockDefinition block);
}
