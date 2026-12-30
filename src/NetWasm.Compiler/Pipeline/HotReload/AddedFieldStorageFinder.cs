// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The generic ones make the accesses of a field, which an edit brings with the field's type (AddedFieldAccessorResolver).
internal sealed class AddedFieldStorageFinder(ITypeFinderFactory types, IMethodRepositoryFactory methods) : IAddedFieldStorageFinder
{
    private readonly ITypeFinderFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public ImmutableArray<EntityKey> Find(MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var definitions = _methods.Create(metadata);
        return [.. _types.Create(metadata).FindType("System.Runtime.CompilerServices.AddedFields", "hot reload").Methods.Select(definitions.GetMethod)
            .Where(static method => method.GenericArity == 0 && method.Name != ".cctor").Select(static method => method.Key)];
    }
}
