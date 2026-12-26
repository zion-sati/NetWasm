// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

// Once for each reached method that needs a JavaScript host (MethodDefinitionModel.RequiresJavaScriptHost) in a
// program no JavaScript host runs: it throws PlatformNotSupportedException when called, as .NET's JavaScript interop does
// off the browser.
internal sealed class JavaScriptHostRequirementFinder(IJavaScriptHostMethodFinder methods) : IProgramWarningFinder
{
    private readonly IJavaScriptHostMethodFinder _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public IEnumerable<ProgramWarning> Find(ReachableProgram program, ISymbolFormatter symbols, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(preparation);
        return preparation.World.JavaScriptHost
            ? []
            : _methods.Find(program, symbols).Select(static method => new ProgramWarning(DiagnosticCode.JavaScriptInteropWithoutHost, method,
                $"{method} needs a JavaScript host, which this program does not have; calling it throws PlatformNotSupportedException. " +
                "Build with NetWasmRawWasm=true to run in a JavaScript host, or keep the call unreached, or set " +
                "NetWasmJavaScriptInteropAsError to make this an error."));
    }
}
