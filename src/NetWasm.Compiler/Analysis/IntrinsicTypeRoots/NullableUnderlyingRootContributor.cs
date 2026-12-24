// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Nullable.GetUnderlyingType and Array.SetValue answer with the T of a Nullable<T> the program reaches.
internal sealed class NullableUnderlyingRootContributor(INullableTypeResolver nullableTypes) : IIntrinsicRootContributor
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.InspectNullable) return;
        roots.RuntimeTypes.UnionWith(sources.Types.Select(_nullableTypes.Resolve).OfType<CliTypeIdentity>());
    }
}
