// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Blocks;

// The diagnostic of a body that cannot be split into blocks.
internal static class InvalidMethodBody
{
    public static CompilerException At(CilMethodBody methodBody, int offset, string message) =>
        new(new CompilerDiagnostic(DiagnosticCode.InvalidCil, message, methodBody.Method.Name, offset));
}
