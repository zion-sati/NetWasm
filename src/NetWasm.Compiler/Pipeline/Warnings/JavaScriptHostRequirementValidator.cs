// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// A project that makes NW1023 an error (NetWasmJavaScriptInteropAsError) fails naming every method.
internal sealed class JavaScriptHostRequirementValidator(IJavaScriptHostMethodFinder methods) : IJavaScriptHostRequirementValidator
{
    private readonly IJavaScriptHostMethodFinder _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Validate(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        if (preparation.World.JavaScriptHost || !preparation.JavaScriptInteropAsError || _methods.Find(program, symbols) is not [var first, ..] required)
            return;
        throw new CompilerException(new CompilerDiagnostic(
            DiagnosticCode.JavaScriptInteropWithoutHost,
            $"the program reaches JavaScript interop, which needs a JavaScript host it does not have: {string.Join(", ", required)}. " +
            "Build with NetWasmRawWasm=true to run in a JavaScript host, or keep the call unreached.",
            first));
    }
}
