// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public sealed class WitCatalogWorldItemValidator : IWitCatalogWorldItemValidator
{
    public void Validate(WitDocument document, WitWorld world)
    {
        foreach (var item in world.Imports.Concat(world.Exports))
        {
            if (item is null
                || (item.InterfaceId is null) == (item.Function is null)
                || item.InterfaceId is { } interfaceId
                    && ((uint)interfaceId >= (uint)document.Interfaces.Length
                        || document.Interfaces[interfaceId] is null))
            {
                throw ComponentException.Invalid(
                    "WIT provider catalog world contains an invalid item");
            }
        }
    }
}
