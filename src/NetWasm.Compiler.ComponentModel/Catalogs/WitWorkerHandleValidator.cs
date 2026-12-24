// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitWorkerHandleValidator
{
    void Validate(WitDocument document, ImmutableArray<int> typeIds);
}

/// <summary>Checks that every handle among the types names a resource, directly or through aliases.</summary>
public sealed class WitWorkerHandleValidator : IWitWorkerHandleValidator
{
    public void Validate(WitDocument document, ImmutableArray<int> typeIds)
    {
        ArgumentNullException.ThrowIfNull(document);
        var resources = new Dictionary<int, bool>();
        foreach (var id in typeIds)
        {
            var kind = document.Types[id].Kind;
            if (kind.ValueKind == JsonValueKind.Object && kind.TryGetProperty("handle", out var handle)
                && !IsResource(document, handle.EnumerateObject().Single().Value.GetInt32(), resources))
            {
                throw ComponentException.Invalid("WIT worker handle does not reference a resource type");
            }
        }
    }

    private static bool IsResource(WitDocument document, int id, Dictionary<int, bool> resolved)
    {
        if (resolved.TryGetValue(id, out var resource))
        {
            return resource;
        }
        var kind = document.Types[id].Kind;
        resource = kind.ValueKind == JsonValueKind.String
            || kind.TryGetProperty("type", out var alias) && alias.ValueKind == JsonValueKind.Number
                && IsResource(document, alias.GetInt32(), resolved);
        resolved.Add(id, resource);
        return resource;
    }
}
