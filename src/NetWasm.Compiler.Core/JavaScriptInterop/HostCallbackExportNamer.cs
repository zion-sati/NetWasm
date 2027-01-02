// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// `netwasm.callback.<import>.<parameter>`, with the import's name from IJavaScriptImportNamer: it tells the methods of
// different assemblies apart, and adding an unrelated method keeps it.
public sealed class HostCallbackExportNamer(IJavaScriptImportNamer imports) : IHostCallbackExportNamer
{
    private readonly IJavaScriptImportNamer _imports = imports ?? throw new ArgumentNullException(nameof(imports));

    public ImmutableDictionary<(EntityKey Method, int ParameterIndex), string> Name(
        ImmutableArray<MethodDefinitionModel> importMethods, ImmutableArray<HostCallbackDeclaration> callbacks)
    {
        if (callbacks.IsDefault) throw new ArgumentNullException(nameof(callbacks));
        var names = _imports.Name(importMethods);
        return callbacks.ToImmutableDictionary(
            callback => (callback.ImportMethod, callback.ParameterIndex),
            callback => $"netwasm.callback.{names[callback.ImportMethod]}.{callback.ParameterIndex}");
    }
}
