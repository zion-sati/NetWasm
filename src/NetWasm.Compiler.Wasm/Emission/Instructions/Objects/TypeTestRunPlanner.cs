// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

/// <summary>
/// The matching type ids as runs of consecutive ids, in order. The ids from the target's through its last subtype's are the types
/// derived from it, so where matching ids fall among them that interval is one run: a type in it that the program never
/// allocates is never an object's type, and would match if it were. Matches outside it, by array covariance or variance, keep
/// their own runs. A shared array's id joins no run unless that interval holds it.
/// </summary>
internal sealed class TypeTestRunPlanner(
    ITypeLayoutProvider typeLayouts, INullableTypeResolver nullableTypes, ITypeRunFinder finder) : ITypeTestRunPlanner
{
    private readonly ITypeLayoutProvider _typeLayouts = typeLayouts ?? throw new ArgumentNullException(nameof(typeLayouts));
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeRunFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));

    public TypeTestRuns Plan(TypeTestSiteModel site)
    {
        ArgumentNullException.ThrowIfNull(site);
        var ids = ImmutableArray.CreateBuilder<ProgramNumber>(site.MatchingTypes.Length + 2);
        ids.AddRange(site.MatchingTypes.Where(static type => !SharedArrayShapes.IsShared(type)).Select(TypeId));
        var matches = ids.Count;
        var target = _nullableTypes.Resolve(site.TargetType) ?? site.TargetType;
        if (_typeLayouts.GetObjectLayout(target, out var layout))
        {
            ids.Add(layout.TypeId);
            ids.Add(layout.LastSubtypeId);
        }
        var shared = ids.Count;
        ids.AddRange(site.MatchingTypes.Where(SharedArrayShapes.IsShared).Select(TypeId));

        return _finder.Find(new(ids.DrainToImmutable(), matches, shared));
    }

    private ProgramNumber TypeId(CliTypeIdentity type) => _typeLayouts.GetObjectLayout(type).TypeId;
}
