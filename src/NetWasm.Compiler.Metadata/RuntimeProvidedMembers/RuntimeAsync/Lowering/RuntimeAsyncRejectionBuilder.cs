// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncRejectionBuilder : IRuntimeAsyncRejectionBuilder
{
    private readonly ISymbolFormatter _symbols;

    public RuntimeAsyncRejectionBuilder(ISymbolFormatter symbols)
    {
        _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    }

    public CompilerException Build(MethodInstanceModel method, string problem) => new(new CompilerDiagnostic(
        DiagnosticCode.UnsupportedCil,
        $"is a runtime-async method (MethodImplOptions.Async) that {problem}, which NetWasm's runtime async lowering " +
        "does not handle yet; build its assembly without runtime-async=on",
        _symbols.Format(method.Definition)));
}
