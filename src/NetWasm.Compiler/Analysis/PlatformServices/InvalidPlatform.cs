// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// The error for a platform declaration the program cannot use.
internal static class InvalidPlatform
{
    public static CompilerException Because(string reason) =>
        new(new CompilerDiagnostic(DiagnosticCode.PlatformService, "platform: " + reason));
}
