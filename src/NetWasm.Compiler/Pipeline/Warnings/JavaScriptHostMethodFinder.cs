// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Warnings;

internal sealed class JavaScriptHostMethodFinder : IJavaScriptHostMethodFinder
{
    public ImmutableArray<string> Find(ReachableProgram program, ISymbolFormatter symbols)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(symbols);
        return
        [
            .. program.Methods.Values.Concat(program.ConstructedMethods.Values)
                .Select(static body => body.Method.Definition)
                .Where(static method => method.RequiresJavaScriptHost)
                .DistinctBy(static method => method.Key)
                .Select(symbols.Format)
                .Order(StringComparer.Ordinal),
        ];
    }
}
