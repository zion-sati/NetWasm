// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An array has no definition of its own. Its attributes and what it implements beside its element's interfaces are System.Array's.
internal sealed class DescribedTypeObstacleFinder(IAddedTypeObstacleFinder inner, ILayoutBaseTypeResolverFactory bases) : IAddedTypeObstacleFinder
{
    private readonly IAddedTypeObstacleFinder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly ILayoutBaseTypeResolverFactory _bases = bases ?? throw new ArgumentNullException(nameof(bases));

    public string? Find(CliTypeIdentity type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(request);
        return _inner.Find(type.Shape is CliTypeShape.SzArray or CliTypeShape.Array ? _bases.Create(request.Metadata).Resolve(type)! : type, kept, request, metadata);
    }
}
