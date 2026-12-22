// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal sealed class LaneRootExcluder(IRootSourceRemover sources) : ILaneRootExcluder
{
    private readonly IRootSourceRemover _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    public MethodRootMap Exclude(MethodRootMap roots, ImmutableHashSet<int> laneLocals, ImmutableHashSet<int> confinedArguments)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(laneLocals);
        ArgumentNullException.ThrowIfNull(confinedArguments);
        if (laneLocals.IsEmpty && confinedArguments.IsEmpty) return roots;
        return _sources.Remove(roots, source =>
            source.Kind is RootSourceKind.Local or RootSourceKind.ManagedAddressLocal && laneLocals.Contains(source.Index) ||
            source.Kind is RootSourceKind.Argument or RootSourceKind.ManagedAddressArgument && confinedArguments.Contains(source.Index));
    }
}
