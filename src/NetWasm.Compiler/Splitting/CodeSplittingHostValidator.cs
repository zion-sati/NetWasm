// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

internal interface ICodeSplittingHostValidator
{
    // Rejects a split build whose host cannot load its pieces.
    void Validate(CompilerOptions options);
}

/// <summary>
/// A piece is fetched and linked by the JavaScript host; a component or WASI host links one module, so a split build for
/// it fails before any work.
/// </summary>
internal sealed class CodeSplittingHostValidator : ICodeSplittingHostValidator
{
    public void Validate(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.CodeSplitting && (options.PlainCoreModule || options.Barebones ||
            options.WitPath is not null && !options.UseJavaScriptExportBoundary))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.CodeSplittingWithoutJavaScriptHost,
                "code splitting needs the JavaScript host, which loads the pieces; a WebAssembly component, " +
                "WASI or barebones build has no host to load them. Turn NetWasmCodeSplitting off for this build"));
        }
    }
}
