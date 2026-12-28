// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

internal sealed partial record ManagedStaticData(
    int EndAddress,
    ImmutableDictionary<EntityKey, StaticFieldLayout> StaticFields,
    ImmutableDictionary<string, StaticFieldLayout> ConstructedStaticFields,
    ImmutableDictionary<string, StringLayout> Strings,
    ImmutableDictionary<ManagedExceptionKind, int> ExceptionObjects,
    ImmutableArray<DataSegment> Segments,
    ImmutableArray<TypeDescriptorLayout> TypeDescriptors,
    ImmutableArray<ConstructedTypeDescriptorLayout> ConstructedTypeDescriptors,
    ImmutableArray<ValueTypeDescriptorLayout> ValueTypeDescriptors,
    ImmutableArray<int> StaticRootAddresses);

internal sealed partial record ManagedStaticData
{
    // The type initializers whose types start with their values in the static data: they run nowhere and nothing
    // checks that they ran.
    public ImmutableHashSet<EntityKey> PreinitializedInitializers { get; init; } = [];

    public ImmutableArray<MetadataTypeDescriptorLayout> MetadataTypeDescriptors { get; init; } = [];

    public ImmutableArray<EnumMetadataLayout> EnumMetadata { get; init; } = [];

    public ImmutableArray<StructMarshallingLayout> StructMarshalling { get; init; } = [];

    public ImmutableArray<CliTypeIdentity> UninitializedObjectTypes { get; init; } = [];

    // The registered instantiations of interfaces with variance: a type converts to one that it does not name.
    public ImmutableArray<CliTypeIdentity> VariantInterfaces { get; init; } = [];

    public ImmutableDictionary<string, int> MethodDescriptors { get; init; } =
        ImmutableDictionary<string, int>.Empty;

    public ImmutableDictionary<string, int> FieldDescriptors { get; init; } =
        ImmutableDictionary<string, int>.Empty;

    public ImmutableDictionary<string, int> PropertyDescriptors { get; init; } =
        ImmutableDictionary<string, int>.Empty;

    public int MemberDescriptorDeclaringTypeIdOffset { get; init; }

    public int MemberDescriptorRequiresDeclaringTypeOffset { get; init; }

    // Each piece of the data and where it is.
    public ImmutableArray<KeyValuePair<StaticDataKey, StaticDataPlacement>> Placements { get; init; } = [];

    public int TypeTableAddress { get; init; }

    // The type IDs and static roots the program has room for, where edits may add some.
    public int? TypeCapacity { get; init; }
    public int? StaticRootCapacity { get; init; }

    // The static data that only the runtime's setup reads.
    public ImmutableArray<MemoryRegion> SetupOnlyData { get; init; } = [];

    // The assemblies Type.Assembly can report, at their type table index - 1; empty where unreachable.
    public ImmutableArray<AssemblyIdentity> RuntimeAssemblies { get; init; } = [];

    // Static Type objects by type canonical name.
    public ImmutableDictionary<string, int> TypeObjects { get; init; } =
        ImmutableDictionary<string, int>.Empty;

    // The runs those objects lie in.
    public ImmutableArray<TypeObjectRun> TypeObjectRuns { get; init; } = [];

    public int TypeObjectCacheAddress { get; init; }

    // The shared arrays' cast table (SharedArrayTargetDataBuilder), and its entries after the shapes; 0 without one.
    public int StringLiteralsStart { get; init; }
    public int StringLiteralsEnd { get; init; }
    public int SharedArrayTargetsAddress { get; init; }

    public int SharedArrayTargetCount { get; init; }

    // The table of StaticRootAddresses the runtime reads (StaticRootTableBuilder); 0 without any.
    public int StaticRootTableAddress { get; init; }
}
