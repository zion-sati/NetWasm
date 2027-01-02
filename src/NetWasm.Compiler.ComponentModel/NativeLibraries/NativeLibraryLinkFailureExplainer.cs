// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

// Undefined functions are most often another library's, so the message says how to add one.
public sealed class NativeLibraryLinkFailureExplainer : INativeLibraryLinkFailureExplainer
{
    private const string UndefinedSymbol = "undefined symbol: ";

    public CompilerException Explain(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var undefined = result.StandardError.Split('\n', StringSplitOptions.TrimEntries)
            .Select(static line => (Line: line, At: line.IndexOf(UndefinedSymbol, StringComparison.Ordinal)))
            .Where(static found => found.At >= 0)
            .Select(static found => $"'{found.Line[(found.At + UndefinedSymbol.Length)..]}'")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return new(new CompilerDiagnostic(DiagnosticCode.NativeInterop, undefined.Length == 0
            ? $"the program's native libraries do not link: {result.FailureDescription}"
            : $"the program's native libraries use {string.Join(", ", undefined)}, which nothing defines: add the archive that " +
                "does as another NativeLibrary item, or define each as a method marked [UnmanagedCallersOnly(EntryPoint = \"...\")]"));
    }
}
