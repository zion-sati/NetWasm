// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Resources;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// The tables are the assemblies' own: a compilation takes no satellite assembly (MetadataCompilationLoader), so the neutral
// text is what ResourceManager returns under every culture. Only string entries are read, from their bytes; the reader
// creates no object a table might describe.
internal sealed class LibraryStringTable(MetadataCompilationSnapshot metadata) : ILibraryStringTable
{
    private const string StringType = "ResourceTypeCode.String";

    private readonly MetadataCompilationSnapshot _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    private readonly ConcurrentDictionary<CliTypeIdentity, FrozenDictionary<string, string>> _tables = new();

    public string? Find(CliTypeIdentity table, string key)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(key);
        return _tables.GetOrAdd(table, Read).GetValueOrDefault(key);
    }

    private FrozenDictionary<string, string> Read(CliTypeIdentity table)
    {
        var name = table.FullName + ".resources";
        var resource = _metadata.Assemblies.Where(assembly => assembly.Identity == table.Assembly)
            .SelectMany(assembly => assembly.ManifestResources).FirstOrDefault(resource => resource.Name == name);
        return resource is null ? FrozenDictionary<string, string>.Empty : Strings(resource.Data).ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static Dictionary<string, string> Strings(ReadOnlyMemory<byte> table)
    {
        var strings = new Dictionary<string, string>(StringComparer.Ordinal);
        using var reader = new ResourceReader(new MemoryStream(table.ToArray(), writable: false));
        var entries = reader.GetEnumerator();
        while (entries.MoveNext())
        {
            var key = (string)entries.Key;
            reader.GetResourceData(key, out var type, out var data);
            if (type == StringType)
            {
                strings[key] = new BinaryReader(new MemoryStream(data, writable: false)).ReadString();
            }
        }
        return strings;
    }
}
