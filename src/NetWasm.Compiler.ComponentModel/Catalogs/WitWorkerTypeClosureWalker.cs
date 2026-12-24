// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitWorkerTypeClosureWalker
{
    ImmutableArray<int> Walk(WitDocument document, ImmutableArray<WitTypeReference> roots);
}

/// <summary>Walks the types the roots reach, each once, without renumbering document-local IDs.</summary>
public sealed class WitWorkerTypeClosureWalker(
    IWitWorkerTypeReferenceReader references,
    IWitTypeIdentityFormatter types) : IWitWorkerTypeClosureWalker
{
    private readonly IWitWorkerTypeReferenceReader _references = references ??
        throw new ArgumentNullException(nameof(references));
    private readonly IWitTypeIdentityFormatter _types = types ??
        throw new ArgumentNullException(nameof(types));

    public ImmutableArray<int> Walk(WitDocument document, ImmutableArray<WitTypeReference> roots)
    {
        ArgumentNullException.ThrowIfNull(document);
        var visited = new HashSet<int>();
        var path = new HashSet<int>();
        foreach (var root in roots)
        {
            Traverse(document, root, visited, path);
        }
        return [.. visited];
    }

    private void Traverse(
        WitDocument document,
        WitTypeReference reference,
        HashSet<int> visited,
        HashSet<int> path)
    {
        if (reference is not WitTypeReference.Defined defined)
        {
            _types.Format(document, reference);
            return;
        }
        var id = defined.Id;
        if ((uint)id >= (uint)document.Types.Length || document.Types[id] is not { } type
            || type.Id != id)
        {
            throw ComponentException.Invalid("WIT worker contract references an unknown type");
        }
        if (!path.Add(id))
        {
            throw ComponentException.Invalid("WIT worker type closure contains a cycle");
        }
        if (visited.Add(id))
        {
            foreach (var child in _references.Read(type.Kind))
            {
                Traverse(document, child, visited, path);
            }
        }
        path.Remove(id);
    }
}
