// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout;

internal sealed class ManagedStaticDataBuildState
{
    public Dictionary<EntityKey, StaticFieldLayout> StaticFields { get; } = [];
    public Dictionary<string, StaticFieldLayout> ConstructedStaticFields { get; } =
        new(StringComparer.Ordinal);
    public Dictionary<string, StringLayout> Strings { get; } =
        new(StringComparer.Ordinal);
    // The type initializers whose types start with their values in the static data and need no run.
    public HashSet<EntityKey> PreinitializedInitializers { get; } = [];
    public Dictionary<ManagedExceptionKind, int> ExceptionObjects { get; } = [];
    public Dictionary<string, int> TypeObjects { get; } = new(StringComparer.Ordinal);
    public ImmutableArray<TypeObjectRun> TypeObjectRuns { get; set; } = [];
    public int TypeObjectCacheAddress { get; set; }
    // Where the running program walks its string literals; none for a program that starts by itself.
    public StaticDataPlacement? KeptStringLiterals { get; init; }
    // The static roots of the running program; none for a program that starts by itself.
    public ImmutableArray<int> KeptStaticRoots { get; init; } = [];
    public int StringLiteralsStart { get; set; }
    public int StringLiteralsEnd { get; set; }
    public int SharedArrayTargetsAddress { get; set; }
    public int SharedArrayTargetCount { get; set; }
    public ImmutableArray<DataSegment>.Builder Segments { get; } =
        ImmutableArray.CreateBuilder<DataSegment>();
    public ImmutableArray<TypeDescriptorLayout>.Builder TypeDescriptors { get; } =
        ImmutableArray.CreateBuilder<TypeDescriptorLayout>();
    public ImmutableArray<ConstructedTypeDescriptorLayout>.Builder
        ConstructedTypeDescriptors
    { get; } =
            ImmutableArray.CreateBuilder<ConstructedTypeDescriptorLayout>();
    public ImmutableArray<ValueTypeDescriptorLayout>.Builder ValueTypeDescriptors { get; } =
        ImmutableArray.CreateBuilder<ValueTypeDescriptorLayout>();
    public ImmutableArray<MetadataTypeDescriptorLayout>.Builder MetadataTypeDescriptors { get; } =
        ImmutableArray.CreateBuilder<MetadataTypeDescriptorLayout>();
    public Dictionary<CliTypeIdentity, PendingEnumMetadata> PendingEnumMetadata { get; } = [];
    public ImmutableArray<EnumMetadataLayout>.Builder EnumMetadata { get; } =
        ImmutableArray.CreateBuilder<EnumMetadataLayout>();
    public List<PendingStructMarshalling> PendingStructMarshalling { get; } = [];
    public ImmutableArray<StructMarshallingLayout>.Builder StructMarshalling { get; } =
        ImmutableArray.CreateBuilder<StructMarshallingLayout>();
    public Dictionary<string, int> MethodDescriptors { get; } =
        new(StringComparer.Ordinal);
    public Dictionary<string, int> FieldDescriptors { get; } =
        new(StringComparer.Ordinal);
    public Dictionary<string, int> PropertyDescriptors { get; } =
        new(StringComparer.Ordinal);
    public List<PendingRuntimeTypeFacts> PendingTypeFacts { get; } = [];

    public List<CliTypeIdentity> VariantInterfaces { get; } = [];
    public int TypeTableAddress { get; set; }
    // The type IDs the program has room for, where edits may add types.
    public int? TypeCapacity { get; set; }
    public ImmutableArray<MemoryRegion> SetupOnlyData { get; set; } = [];
    // The assemblies of the registered types, at their type table index - 1.
    public ImmutableArray<AssemblyIdentity> RuntimeAssemblies { get; set; } = [];
    public int? MemberDescriptorDeclaringTypeIdOffset { get; set; }
    public int? MemberDescriptorRequiresDeclaringTypeOffset { get; set; }
    public ImmutableArray<int>.Builder StaticRoots { get; } =
        ImmutableArray.CreateBuilder<int>();
    public int StaticRootTableAddress { get; set; }
    // The roots the running program's table has room for, or the spare ones a program that starts by itself gives edits.
    public int? KeptStaticRootCapacity { get; init; }
    public int SpareStaticRoots { get; init; }
    public int? StaticRootCapacity { get; set; }
    // The roots the table holds, in ascending order.
    public ImmutableArray<int> StaticRootAddresses { get; set; } = [];
    public StaticDataSpace Space { get; init; } = new(ManagedLayoutSnapshot.StaticDataStart);
}
