// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Like native AOT, RunClassConstructor compiles the initializers of types whose handles the program names directly (type
// tokens and type operands); other types keep only the initializers their own static accesses require.
internal sealed class ClassInitializerRootContributor : IIntrinsicRootContributor
{
    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.RunClassConstructors) return;
        roots.InitializedTypes.UnionWith(sources.Handles.Where(type => !type.ContainsGenericParameters &&
            type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation));
    }
}
