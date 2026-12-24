// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel;

public sealed class WitCoreBindingApplier(IWitCoreBindingInventoryReader inventories) : IWitCoreBindingApplier
{
    private readonly IWitCoreBindingInventoryReader _inventories =
        inventories ?? throw new ArgumentNullException(nameof(inventories));

    public WitDocument Apply(
        WitDocument document,
        WitWorld world,
        string coreBindingInventory)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);
        var inventory = _inventories.Read(coreBindingInventory);
        var resolved = world with
        {
            Imports = ResolveItems(
                document, world.Imports, inventory.Imports, "import"),
            Exports = ResolveItems(
                document, world.Exports, inventory.Exports, "export"),
        };
        var index = document.Worlds.IndexOf(world);
        if (index < 0)
        {
            throw ComponentException.Invalid("selected WIT world does not belong to its document");
        }
        return document with { Worlds = document.Worlds.SetItem(index, resolved) };
    }

    private static ImmutableArray<WitWorldItem> ResolveItems(
        WitDocument document,
        ImmutableArray<WitWorldItem> items,
        ImmutableDictionary<string, ImmutableHashSet<string>> namespaces,
        string direction)
    {
        foreach (var duplicate in items
                     .Where(item => item.InterfaceId is not null)
                     .GroupBy(item => item.InterfaceId!.Value)
                     .Where(group => group.Count() > 1))
        {
            var definition = document.Interfaces[duplicate.Key];
            throw ComponentException.Invalid(
                $"WIT {direction} interface '{definition.Key}' " +
                "has multiple world placements; managed instance selection is ambiguous");
        }

        return
        [
            .. items.Select(item => ResolveItem(document, item, namespaces, direction)),
        ];
    }

    // The core module names an interface by its world key, its version as its
    // compatibility version; the inventory must hold exactly its members there.
    private static WitWorldItem ResolveItem(
        WitDocument document,
        WitWorldItem item,
        ImmutableDictionary<string, ImmutableHashSet<string>> namespaces,
        string direction)
    {
        if (item.InterfaceId is not { } interfaceId)
        {
            return item with { CoreBindingName = string.Empty };
        }

        var coreName = CanonicalAbiNames.CoreInterfaceName(item.Name);
        var expectedMembers = ExpectedMembers(document, document.Interfaces[interfaceId], direction);
        if (expectedMembers.Count != 0 &&
            (!namespaces.TryGetValue(coreName, out var members) || !members.SetEquals(expectedMembers)))
        {
            throw ComponentException.Invalid(
                $"WIT {direction} interface '{item.Name}' has no exact core binding namespace and member inventory");
        }
        return item with { CoreBindingName = coreName };
    }

    private static ImmutableHashSet<string> ExpectedMembers(
        WitDocument document,
        WitInterface definition,
        string direction)
    {
        var members = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var function in definition.Functions)
        {
            members.Add(function.Name);
            if (direction == "export")
            {
                members.Add(function.Name + "_post");
            }
        }
        foreach (var typeId in definition.Types.Values)
        {
            var type = document.Types[typeId];
            if (type.Kind.ValueKind != JsonValueKind.String ||
                type.Kind.GetString() != "resource")
            {
                continue;
            }
            ArgumentException.ThrowIfNullOrWhiteSpace(type.Name);
            if (direction == "import")
            {
                members.Add(type.Name + "_drop");
            }
            else
            {
                members.Add(type.Name + "_new");
                members.Add(type.Name + "_rep");
                members.Add(type.Name + "_drop");
                members.Add(type.Name + "_dtor");
            }
        }
        return members.ToImmutable();
    }
}
