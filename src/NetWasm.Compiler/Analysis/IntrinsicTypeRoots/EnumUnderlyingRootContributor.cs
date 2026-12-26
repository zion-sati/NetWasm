// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Enum.GetUnderlyingType answers with the Type of the underlying type of an enum the program reaches.
internal sealed class EnumUnderlyingRootContributor(IEnumDefinitionReader enums) : IIntrinsicRootContributor
{
    private readonly IEnumDefinitionReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.EnumUnderlyingTypes) return;
        roots.RuntimeTypes.UnionWith(sources.Types.Select(_enums.Read).OfType<TypeDefinitionModel>()
            .Select(static definition => definition.EnumUnderlyingType));
    }
}
