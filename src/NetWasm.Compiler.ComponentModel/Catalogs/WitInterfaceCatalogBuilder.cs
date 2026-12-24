// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitInterfaceCatalogBuilder
{
    WitInterfaceCatalog Build(WitDocument document, WitWorld world);
}

public sealed class WitInterfaceCatalogBuilder(
    IWitWorldValidator worlds,
    IWitCatalogWorldItemValidator items,
    IWitWorldSpecifierFormatter worldSpecifiers,
    IWitInterfaceSpecifierFormatter interfaceSpecifiers,
    IWitInterfaceFunctionBuilder functions) : IWitInterfaceCatalogBuilder
{
    private readonly IWitWorldValidator _worlds = worlds ??
        throw new ArgumentNullException(nameof(worlds));
    private readonly IWitCatalogWorldItemValidator _items = items ??
        throw new ArgumentNullException(nameof(items));
    private readonly IWitWorldSpecifierFormatter _worldSpecifiers = worldSpecifiers ??
        throw new ArgumentNullException(nameof(worldSpecifiers));
    private readonly IWitInterfaceSpecifierFormatter _interfaceSpecifiers = interfaceSpecifiers ??
        throw new ArgumentNullException(nameof(interfaceSpecifiers));
    private readonly IWitInterfaceFunctionBuilder _functions = functions ??
        throw new ArgumentNullException(nameof(functions));

    public WitInterfaceCatalog Build(WitDocument document, WitWorld world)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);
        if (document.Interfaces.IsDefault || document.Types.IsDefault
            || world.Imports.IsDefault || world.Exports.IsDefault)
        {
            throw ComponentException.Invalid(
                "WIT interface catalog inputs must contain explicit collections");
        }
        if (string.IsNullOrWhiteSpace(document.NormalizedJson))
        {
            throw ComponentException.Invalid("WIT interface catalog requires normalized source JSON");
        }

        _items.Validate(document, world);
        _worlds.Validate(document, world);
        var modules = new HashSet<string>(StringComparer.Ordinal);
        var interfaces = ImmutableArray.CreateBuilder<WitInterfaceContract>();
        foreach (var item in world.Imports)
        {
            if (item.InterfaceId is not { } interfaceId || item.Function is not null)
            {
                throw ComponentException.Invalid(
                    "WIT provider catalog supports only valid interface imports");
            }

            var definition = document.Interfaces[interfaceId]!;
            var module = _interfaceSpecifiers.Format(definition);
            if (!modules.Add(module))
            {
                throw ComponentException.Invalid(
                    $"WIT provider interface '{module}' is imported more than once");
            }
            interfaces.Add(new(module, _functions.Build(document, definition, module)));
        }

        return new(
            _worldSpecifiers.Format(world),
            document.NormalizedJson,
            [.. interfaces.OrderBy(value => value.Module, StringComparer.Ordinal)]);
    }
}
