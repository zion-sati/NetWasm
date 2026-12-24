// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

internal static class ExceptionRegionDiagnostics
{
    public static CompilerException Invalid(CilMethodBody body, int offset, string message) => new(
        new CompilerDiagnostic(DiagnosticCode.InvalidCil, message, body.Method.Name, offset));
}
