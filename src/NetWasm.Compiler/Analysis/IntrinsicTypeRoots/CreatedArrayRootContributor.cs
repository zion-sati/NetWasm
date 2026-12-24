// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// An array of a reference element the program has no array type of is a shared array (SharedArrayShapes): one type per
// shape, whatever elements the program passes. An array of a value element needs its own type, so CreateInstance gets one
// for the value types the program names by token (typeof) and no others, as Native AOT creates only the arrays it
// compiled; any other value element throws NotSupportedException. CreateInstance allocates the arrays of value elements
// it creates, so the program's own value arrays of the shape, whose types it compiles anyway, are allocated with them.
internal sealed class CreatedArrayRootContributor(IArrayCreationRootPlanner arrayCreation) : IIntrinsicRootContributor
{
    private readonly IArrayCreationRootPlanner _arrayCreation = arrayCreation ?? throw new ArgumentNullException(nameof(arrayCreation));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        var demands = sources.Demands;
        if (demands.CreateArrays)
        {
            Add(_arrayCreation.Plan(ValueSeeds(sources, CliTypeShape.SzArray)), roots);
        }
        if (demands.CreateRectangularArrays || demands.CreateBoundedArrays)
        {
            // The fixed-rank Array.CreateInstance overloads create rank 2 and 3; other ranks
            // use rectangular array types the program constructs itself.
            Add(_arrayCreation.Plan(ValueSeeds(sources, CliTypeShape.Array),
                demands.CreateBoundedArrays ? ArrayCreationRanks.Bounded : ArrayCreationRanks.Rectangular), roots);
        }
    }

    // A value type is named by a token for it or as a type argument of one (typeof(Point?), typeof(IEnumerable<Point>)).
    private static ImmutableArray<CliTypeIdentity> ValueSeeds(IntrinsicRootSources sources, CliTypeShape shape) =>
    [
        .. sources.Handles.Concat(sources.Handles.SelectMany(type => type.TypeArguments)).Where(IsValueElement).Distinct(),
        .. sources.Types.Where(type => type.Shape == shape).Select(type => type.ElementType!).Where(IsValueElement),
    ];

    private static bool IsValueElement(CliTypeIdentity type) => type.StackKind != CliValueKind.ManagedReference;

    private static void Add(RuntimeIntrinsicTypeRootPlan creation, RuntimeIntrinsicTypeRoots roots)
    {
        roots.RuntimeTypes.UnionWith(creation.RuntimeTypes);
        roots.AllocatedTypes.UnionWith(creation.AllocatedTypes);
    }
}
