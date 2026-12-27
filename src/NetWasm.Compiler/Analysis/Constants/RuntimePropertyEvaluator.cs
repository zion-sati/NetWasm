// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// CoreLib's AppContext.ConfiguredValue of a constant name: the project's value of that runtime property, or null. A
// program whose properties are all read by constant names keeps neither the search nor the string it reads
// (RuntimeConfigurationRewriter).
internal sealed class RuntimePropertyEvaluator(
    ISymbolFormatter symbols,
    ImmutableArray<(string Name, string Value)> properties) : IKnownCallEvaluator
{
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public ScalarConstant? Evaluate(MethodInstanceModel method, IReadOnlyList<ScalarConstant> arguments)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(arguments);
        if (method.Definition is not { Name: "ConfiguredValue", IsStatic: true } || arguments is not [ScalarConstant.String name] ||
            _symbols.Format(method.Definition.DeclaringType) != "System.AppContext")
        {
            return null;
        }
        // As the search does, the first property of the name.
        foreach (var property in properties)
        {
            if (property.Name == name.Value) return new ScalarConstant.String(property.Value);
        }
        return new ScalarConstant.Null();
    }
}
