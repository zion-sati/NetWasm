// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal interface IExceptionClauseValidator
{
    // Checks each region's ranges and what its kind allows.
    void Validate(CilMethodBody body, int methodEnd);
}
