// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

// The failure of a list that does not fit the program it was given with.
internal static class InvalidCallReplacementException
{
    public static CompilerException Create(CallReplacementMethod method, string problem) => new(new CompilerDiagnostic(
        DiagnosticCode.InvalidCallReplacement, $"call replacement names method {method}: {problem}"));

    public static CompilerException Create(CallReplacementMethod method, int offset, string problem) => new(
        new CompilerDiagnostic(DiagnosticCode.InvalidCallReplacement,
            $"call replacement at IL_{offset:x4} of method {method}: {problem}", IlOffset: offset));
}
