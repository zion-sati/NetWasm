// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// `<ordinal>.<module>#<function>`, or `<ordinal>.<function>` without a module. Methods whose text is the same (overloads,
// methods of other types or assemblies that import the same function) count up from 0 in declaration order, which adding
// an unrelated method keeps. The ordinal comes first, so no function's own name can look like another one's ordinal.
public sealed class JavaScriptImportNamer : IJavaScriptImportNamer
{
    public ImmutableDictionary<EntityKey, string> Name(ImmutableArray<MethodDefinitionModel> methods)
    {
        if (methods.IsDefault) throw new ArgumentNullException(nameof(methods));
        return methods
            .OrderBy(method => method.Key.Assembly.Name, StringComparer.Ordinal)
            .ThenBy(method => method.Key.MetadataToken)
            .GroupBy(method => Text(method.JSImport!), StringComparer.Ordinal)
            .SelectMany(group => group.Select((method, ordinal) => (method.Key, Name: $"{ordinal}.{group.Key}")))
            .ToImmutableDictionary(named => named.Key, named => named.Name);
    }

    private static string Text(InteropImportDeclaration import) =>
        import.ModuleName is null ? import.FunctionName : $"{import.ModuleName}#{import.FunctionName}";
}
