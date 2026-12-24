// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.ComponentModel.Catalogs;

public interface IWitWorkerRootReader
{
    ImmutableArray<WitTypeReference> Read(ImmutableArray<WitWorkerExport> exports);
}

/// <summary>Reads the types an application's exports name: their parameters, results and resource.</summary>
public sealed class WitWorkerRootReader : IWitWorkerRootReader
{
    public ImmutableArray<WitTypeReference> Read(ImmutableArray<WitWorkerExport> exports)
    {
        var roots = ImmutableArray.CreateBuilder<WitTypeReference>();
        foreach (var export in exports)
        {
            foreach (var parameter in export.Parameters)
            {
                roots.Add(ReadReference(parameter.Type));
            }
            if (export.Result is { } result)
            {
                roots.Add(ReadReference(result));
            }
            if (export.Kind.ResourceType is { } resource)
            {
                roots.Add(new WitTypeReference.Defined(resource));
            }
        }
        return roots.ToImmutable();
    }

    private static WitTypeReference ReadReference(WitWorkerTypeReference reference) =>
        reference switch
        {
            { Kind: "primitive", Primitive: { } primitive, Definition: null } =>
                new WitTypeReference.Primitive(primitive),
            { Kind: "defined", Primitive: null, Definition: { } id } =>
                new WitTypeReference.Defined(id),
            _ => throw ComponentException.Invalid("WIT worker export type reference is invalid"),
        };
}
