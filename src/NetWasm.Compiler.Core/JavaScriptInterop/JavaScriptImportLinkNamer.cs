// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// The host serves each import through a function that converts its method's own types, and finds that function by the
// import's module and name. So methods that import the same JavaScript function need a name each: the first keeps the
// function's, and the others add `#<ordinal>`. A function the host supplies unchanged has its name already.
public sealed class JavaScriptImportLinkNamer : IJavaScriptImportLinkNamer
{
    public ImmutableDictionary<EntityKey, string> Name(ImmutableArray<MethodDefinitionModel> methods, IEnumerable<HostImportIdentity> unchanged)
    {
        if (methods.IsDefault) throw new ArgumentNullException(nameof(methods));
        ArgumentNullException.ThrowIfNull(unchanged);
        var taken = unchanged.Select(import => (import.Module, import.Name)).ToHashSet();
        var ordinals = new Dictionary<(string Module, string Function), int>();
        var names = ImmutableDictionary.CreateBuilder<EntityKey, string>();
        foreach (var method in methods)
        {
            var import = method.JSImport!;
            var module = import.ModuleName ?? RuntimeAbi.HostModule;
            var function = (module, import.FunctionName);
            var ordinal = ordinals.GetValueOrDefault(function);
            // Another function's own name can look like this one's with an ordinal.
            var name = Text(import.FunctionName, ordinal);
            while (!taken.Add((module, name))) name = Text(import.FunctionName, ++ordinal);
            ordinals[function] = ordinal + 1;
            names.Add(method.Key, name);
        }
        return names.ToImmutable();
    }

    private static string Text(string function, int ordinal) => ordinal == 0 ? function : $"{function}#{ordinal}";
}
