// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal sealed class SharedArrayRootContributor(ISharedArrayShapeResolver sharedArrays) : IIntrinsicRootContributor
{
    private readonly ISharedArrayShapeResolver _sharedArrays = sharedArrays ?? throw new ArgumentNullException(nameof(sharedArrays));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        var demands = sources.Demands;
        if (demands.CreateSharedArrays)
        {
            ImmutableArray<int> ranks = demands.CreateBoundedArrays ? ArrayCreationRanks.Bounded
                : demands.CreateRectangularArrays ? ArrayCreationRanks.Rectangular
                : [];
            foreach (var shape in Shapes(demands.CreateArrays, ranks))
            {
                roots.RuntimeTypes.Add(shape);
                roots.AllocatedTypes.Add(shape);
            }
        }
        // MakeArrayType returns a type and allocates nothing: a type of its own for an element the program has the
        // array type of, else the shared shape's for the element (CoreLib's SharedArrays).
        roots.RuntimeTypes.UnionWith(Shapes(demands.MakeVectorTypes, demands.MakeRankedTypes ? ArrayCreationRanks.Bounded : []));
    }

    // A vector's shape is rank 0's.
    private ImmutableArray<CliTypeIdentity> Shapes(bool vector, ImmutableArray<int> ranks) =>
        [.. (vector ? ranks.Insert(0, 0) : ranks).Select(_sharedArrays.Resolve)];
}
