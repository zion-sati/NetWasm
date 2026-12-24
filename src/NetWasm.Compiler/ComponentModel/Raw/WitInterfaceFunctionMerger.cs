// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed class WitInterfaceFunctionMerger : IWitInterfaceFunctionMerger
{
    public ImmutableArray<WitInterfaceFunction> Merge(
        ImmutableArray<WitInterfaceFunction> application,
        ImmutableArray<WitInterfaceFunction> runtime)
    {
        var functions = new Dictionary<(string Interface, string Name),
            WitInterfaceFunction>();
        foreach (var function in application.Concat(runtime))
        {
            ArgumentNullException.ThrowIfNull(function);
            var key = (function.Interface, function.Name);
            if (functions.TryGetValue(key, out var existing))
            {
                if (!existing.Parameters.SequenceEqual(function.Parameters)
                    || !existing.Results.SequenceEqual(function.Results))
                {
                    throw new CompilerException(new CompilerDiagnostic(
                        DiagnosticCode.ComponentContract,
                        "application and runtime WIT imports disagree"));
                }
                continue;
            }
            functions.Add(key, function);
        }
        return
        [
            .. functions.Values
                .OrderBy(function => function.Interface, StringComparer.Ordinal)
                .ThenBy(function => function.Name, StringComparer.Ordinal),
        ];
    }
}
