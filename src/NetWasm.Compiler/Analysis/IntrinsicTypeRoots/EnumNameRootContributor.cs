// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Enum.GetNames returns a string array.
internal sealed class EnumNameRootContributor(IArrayTypeRootAdder arrays) : IIntrinsicRootContributor
{
    private readonly IArrayTypeRootAdder _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.EnumNames) return;
        _arrays.Add(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false), sources.Demands, roots);
    }
}
