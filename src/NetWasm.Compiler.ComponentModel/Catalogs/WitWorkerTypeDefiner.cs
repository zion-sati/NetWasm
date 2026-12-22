// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitWorkerTypeDefiner
{
    ImmutableArray<WitWorkerTypeDefinition> Define(WitDocument document, ImmutableArray<int> typeIds);
}

/// <summary>Defines each type by its document-local ID, its name and the interface that owns it, in ID order.</summary>
public sealed class WitWorkerTypeDefiner(IWitInterfaceSpecifierFormatter interfaces) : IWitWorkerTypeDefiner
{
    private readonly IWitInterfaceSpecifierFormatter _interfaces = interfaces ??
        throw new ArgumentNullException(nameof(interfaces));

    public ImmutableArray<WitWorkerTypeDefinition> Define(WitDocument document, ImmutableArray<int> typeIds)
    {
        ArgumentNullException.ThrowIfNull(document);
        var identities = new HashSet<string>(StringComparer.Ordinal);
        return [.. typeIds.Order().Select(id =>
        {
            var type = document.Types[id];
            var owner = ReadOwner(document, type);
            if (type.Name is not null && (string.IsNullOrWhiteSpace(type.Name)
                || !identities.Add($"{owner!.Identity}#{type.Name}")))
            {
                throw ComponentException.Invalid("WIT worker named type identity is invalid or duplicated");
            }
            return new WitWorkerTypeDefinition(id, type.Name, type.Kind.Clone(), owner);
        })];
    }

    private WitWorkerTypeOwner? ReadOwner(WitDocument document, WitTypeDefinition type)
    {
        if (type.OwnerInterface is not { } owner)
        {
            if (type.Name is not null)
            {
                throw ComponentException.Invalid("named WIT worker type requires a supported interface owner");
            }
            return null;
        }
        if ((uint)owner >= (uint)document.Interfaces.Length
            || document.Interfaces[owner] is not { } definition)
        {
            throw ComponentException.Invalid("WIT worker type references an unknown owner");
        }
        return new("interface", _interfaces.Format(definition));
    }
}
