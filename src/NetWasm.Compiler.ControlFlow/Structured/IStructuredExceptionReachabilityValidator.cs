// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExceptionReachabilityValidator
{
    // Fails unless every exception group the body reaches is known, names the parent its code gives it, and every group is reached.
    void Validate(StructuredMethod method);
}
