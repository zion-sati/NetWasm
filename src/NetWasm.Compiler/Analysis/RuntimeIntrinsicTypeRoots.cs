// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Which runtime intrinsics the reachable methods call that decide the intrinsic type roots: each only turns on as
// methods are reached.
internal readonly record struct RuntimeIntrinsicDemands(
    bool CreateArrays = false,
    bool CreateRectangularArrays = false,
    bool CreateBoundedArrays = false,
    bool CreateSharedArrays = false,
    bool MakeVectorTypes = false,
    bool MakeRankedTypes = false,
    bool RunClassConstructors = false,
    bool AllocateUninitialized = false,
    bool MarshalStructures = false,
    bool StructMarshallingFieldNames = false,
    bool StructMarshallingConstruct = false,
    bool InspectNullable = false,
    bool EnumNames = false,
    bool BoxEnums = false,
    bool BoxArrayElements = false,
    bool EnumValues = false,
    bool TypeBasedEnumValues = false,
    bool EnumUnderlyingTypes = false)
{
    internal bool Any => this != default;
}

/// <summary>
/// The intrinsic type roots planned so far in one closure: the demands of the methods read, every type, handle seed
/// and allocated type planned, and the plan they make. Each type's, seed's and generic Enum.GetValues method's part of
/// the plan depends only on it and the demands, so while the demands stay the same a later plan reads only what is new
/// and adds its part; when they change, everything is planned again.
/// </summary>
internal sealed class RuntimeIntrinsicTypeRoots
{
    // How many of the closure's methods, in the order it reached them, the demands have read.
    internal int MethodsRead { get; set; }

    internal RuntimeIntrinsicDemands Demands { get; set; }

    // The Enum.GetValues methods read, in the order read.
    internal List<MethodInstanceModel> EnumValues { get; } = [];

    internal HashSet<CliTypeIdentity> Types { get; } = [];

    internal HashSet<CliTypeIdentity> Handles { get; } = [];

    internal HashSet<CliTypeIdentity> Allocated { get; } = [];

    // Whether a plan has been made since the demands last changed.
    internal bool Planned { get; set; }

    internal HashSet<CliTypeIdentity> RuntimeTypes { get; } = [];

    internal HashSet<CliTypeIdentity> AllocatedTypes { get; } = [];

    internal HashSet<CliTypeIdentity> InitializedTypes { get; } = [];

    internal HashSet<CliTypeIdentity> UninitializedObjectTypes { get; } = [];

    internal HashSet<CliTypeIdentity> StructMarshallingTypes { get; } = [];

    // The plan so far, as one plan, its lists in canonical order.
    internal RuntimeIntrinsicTypeRootPlan Plan => new(Ordered(RuntimeTypes), Ordered(AllocatedTypes))
    {
        InitializedTypes = Ordered(InitializedTypes),
        UninitializedObjectTypes = Ordered(UninitializedObjectTypes),
        StructMarshallingTypes = Ordered(StructMarshallingTypes),
        StructMarshallingFieldNames = Demands.StructMarshallingFieldNames,
        StructMarshallingConstructors = Demands.MarshalStructures && Demands.StructMarshallingConstruct,
    };

    private static System.Collections.Immutable.ImmutableArray<CliTypeIdentity> Ordered(HashSet<CliTypeIdentity> types) =>
        [.. types.OrderBy(type => type.CanonicalName, System.StringComparer.Ordinal)];
}
