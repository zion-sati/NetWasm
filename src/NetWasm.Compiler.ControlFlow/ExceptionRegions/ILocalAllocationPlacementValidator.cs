// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal interface ILocalAllocationPlacementValidator
{
    // Checks that no localloc lies in a filter or a handler.
    void Validate(CilMethodBody body, ExceptionZoneIndex zones);
}
