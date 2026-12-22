// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal interface IExceptionTransferValidator
{
    // Checks every branch, leave and region terminator against the zones around it.
    void Validate(CilMethodBody body, ExceptionZoneIndex zones);
}
