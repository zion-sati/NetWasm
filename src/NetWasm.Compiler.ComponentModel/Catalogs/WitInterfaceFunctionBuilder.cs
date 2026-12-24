// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public sealed class WitInterfaceFunctionBuilder(IWitTypeIdentityFormatter types) : IWitInterfaceFunctionBuilder
{
    private readonly IWitTypeIdentityFormatter _types = types ??
        throw new ArgumentNullException(nameof(types));

    public ImmutableArray<WitInterfaceFunction> Build(WitDocument document, WitInterface definition, string specifier)
    {
        if (definition.Functions.IsDefault)
        {
            throw ComponentException.Invalid(
                $"WIT provider interface '{specifier}' must declare an explicit function inventory");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var functions = ImmutableArray.CreateBuilder<WitInterfaceFunction>();
        foreach (var function in definition.Functions)
        {
            if (function is null || string.IsNullOrWhiteSpace(function.Name)
                || function.Parameters.IsDefault || !names.Add(function.Name))
            {
                throw ComponentException.Invalid(
                    $"WIT provider interface '{specifier}' has an invalid function inventory");
            }
            functions.Add(new(
                specifier,
                function.Name,
                [.. function.Parameters.Select(parameter =>
                {
                    if (parameter is null)
                    {
                        throw ComponentException.Invalid(
                            $"WIT provider function '{function.Name}' has an invalid parameter");
                    }
                    return _types.Format(document, parameter.Type ?? throw ComponentException.Invalid(
                        $"WIT provider function '{function.Name}' has an invalid parameter type"));
                })],
                function.Result is null ? [] : [_types.Format(document, function.Result)]));
        }
        return [.. functions.OrderBy(value => value.Name, StringComparer.Ordinal)];
    }
}
