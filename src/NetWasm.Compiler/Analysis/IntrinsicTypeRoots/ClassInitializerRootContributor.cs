// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// RunClassConstructor compiles the initializers of the types whose handles it can be given: those the program names directly
// (type tokens and type operands), and those it allocates, whose handles an object's GetType() gives. Other types keep only
// the initializers their own static accesses require.
internal sealed class ClassInitializerRootContributor : IIntrinsicRootContributor
{
    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        if (!sources.Demands.RunClassConstructors) return;
        roots.InitializedTypes.UnionWith(sources.Handles.Concat(sources.Allocated).Where(type => !type.ContainsGenericParameters &&
            type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation));
    }
}
