// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Layout;

// One registered type of the runtime type table: what the GC, allocator, boxing and casting
// read at run time, and what CoreLib reads for its type queries.
internal sealed record RuntimeTypeTableEntry(
    int TypeId,
    uint Flags,
    int ObjectSize,
    ImmutableArray<int> ReferenceOffsets,
    int BaseTypeId,
    ImmutableArray<int> AssignableTypeIds)
{
    public bool HasFinalizer { get; init; }

    // A value type's unboxed layout, which a boxed value type has besides its object layout.
    public RuntimeValueLayout? Value { get; init; }

    // Generic arguments in declaration order, for a generic instantiation or definition.
    public ImmutableArray<int> GenericArgumentTypeIds { get; init; } = [];

    // A nested type's enclosing type or a generic parameter's owner (DeclaringType), or an array,
    // pointer or by-reference type's element (GetElementType); no type has both. 0 for none.
    public int RelatedTypeId { get; init; }

    // The open definition of a generic instantiation, or 0.
    public int GenericDefinitionTypeId { get; init; }

    // The index (from 1) of the assembly Type.Assembly reports, or 0.
    public int AssemblyIndex { get; init; }

    // The TypeAttributes Type.Attributes reports.
    public int TypeAttributes { get; init; }

    // The registered interfaces among AssignableTypeIds the type implements itself, which
    // GetInterfaces reports with its base types'; an interface reached only through variance is not one.
    public ImmutableArray<int> ImplementedInterfaceTypeIds { get; init; } = [];
}

internal sealed record RuntimeValueLayout(
    int Size,
    int BoxedPayloadOffset,
    ImmutableArray<int> ReferenceOffsets);

internal sealed record RuntimeTypeTableRequest(
    ImmutableArray<RuntimeTypeTableEntry> Entries,
    int ReferenceSize,
    bool IncludeGenericArguments,
    bool IncludeRelatedTypes,
    bool IncludeGenericDefinitions)
{
    // The type IDs the table has room for, zero included; none for just those it describes.
    public int? Capacity { get; init; }

    // The bytes each section and the assembly table start at a multiple of: an entry an edit adds then fills what its section
    // leaves of the last one and moves none after it. None where each follows the one before.
    public int? SectionMultiple { get; init; }

    // Whether the table holds the assembly runs.
    public bool IncludeAssemblies { get; init; }

    // The index of the assembly GetEntryAssembly reports, or 0.
    public int EntryAssemblyIndex { get; init; }

    // The highest assembly index the program registered, which may belong to an assembly none of whose types the
    // table describes (one the program lists, or one with only resources).
    public int HighestAssemblyIndex { get; init; }

    // The program's assemblies (ProgramAssemblyTableEncoder), appended byte-aligned past the bit stream with its
    // offset in header field 20; empty where the program cannot ask for them.
    public ImmutableArray<byte> AssemblyTable { get; init; } = [];

    // Whether each type's shape holds its TypeAttributes, as an index into the distinct values.
    public bool IncludeTypeAttributes { get; init; }

    // Whether a bit per extra assignable type says the type implements it.
    public bool IncludeInterfaces { get; init; }
}
