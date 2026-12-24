// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ComponentModel;

public sealed class WitCoreBindingInventoryReader : IWitCoreBindingInventoryReader
{
    private const string Prefix = "cm32p2";

    public WitCoreBindingInventory Read(string wat)
    {
        if (string.IsNullOrWhiteSpace(wat))
        {
            throw ComponentException.Tool(
                "wasm-tools returned an empty WIT core binding inventory");
        }

        var imports = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var exports = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var line in wat.Split('\n'))
        {
            var value = line.TrimStart();
            if (value.StartsWith("(import \"", StringComparison.Ordinal))
            {
                var module = ReadFirstString(value, "(import \"");
                var name = ReadNextString(value, module);
                if (TryReadImportNamespace(
                        module,
                        out var importNamespace,
                        out var exportedResource))
                {
                    AddMember(
                        exportedResource ? exports : imports,
                        importNamespace,
                        name);
                }
                continue;
            }
            if (value.StartsWith("(export \"", StringComparison.Ordinal))
            {
                var name = ReadFirstString(value, "(export \"");
                if (TryReadExportNamespace(
                        name,
                        out var exportNamespace,
                        out var exportMember))
                {
                    AddMember(exports, exportNamespace, exportMember);
                }
            }
        }
        return new(ToImmutable(imports), ToImmutable(exports));
    }

    private static void AddMember(
        Dictionary<string, HashSet<string>> inventory,
        string coreNamespace,
        string member)
    {
        if (!inventory.TryGetValue(coreNamespace, out var members))
        {
            members = new(StringComparer.Ordinal);
            inventory.Add(coreNamespace, members);
        }
        members.Add(member);
    }

    private static ImmutableDictionary<string, ImmutableHashSet<string>> ToImmutable(
        Dictionary<string, HashSet<string>> inventory) =>
        inventory.ToImmutableDictionary(
            pair => pair.Key,
            pair => pair.Value.ToImmutableHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);

    private static string ReadFirstString(string line, string prefix)
    {
        var end = line.IndexOf('"', prefix.Length);
        if (end < 0)
        {
            throw ComponentException.Tool(
                "wasm-tools returned an invalid WIT core binding inventory");
        }
        return line[prefix.Length..end];
    }

    private static string ReadNextString(string line, string firstValue)
    {
        var firstEnd = "(import \"".Length + firstValue.Length;
        var start = line.IndexOf('"', firstEnd + 1);
        var end = start < 0 ? -1 : line.IndexOf('"', start + 1);
        if (start < 0 || end < 0)
        {
            throw ComponentException.Tool(
                "wasm-tools returned an invalid WIT core binding inventory");
        }
        return line[(start + 1)..end];
    }

    private static bool TryReadImportNamespace(
        string module,
        out string value,
        out bool exportedResource)
    {
        exportedResource = false;
        if (module == Prefix)
        {
            value = string.Empty;
            return true;
        }
        var prefix = Prefix + "|";
        if (!module.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = string.Empty;
            return false;
        }
        value = module[prefix.Length..];
        const string exportedResourcePrefix = "_ex_";
        if (value.StartsWith(exportedResourcePrefix, StringComparison.Ordinal))
        {
            value = value[exportedResourcePrefix.Length..];
            exportedResource = true;
        }
        return value.Length > 0;
    }

    private static bool TryReadExportNamespace(
        string name,
        out string value,
        out string member)
    {
        var prefix = Prefix + "|";
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
        {
            value = string.Empty;
            member = string.Empty;
            return false;
        }
        var separator = name.IndexOf('|', prefix.Length);
        if (separator < 0)
        {
            value = string.Empty;
            member = string.Empty;
            return false;
        }
        value = name[prefix.Length..separator];
        member = name[(separator + 1)..];
        return value.Length > 0 && member.Length > 0;
    }
}
