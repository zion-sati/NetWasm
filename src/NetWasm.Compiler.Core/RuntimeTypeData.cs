// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Core;

/// <summary>
/// The structure-marshalling descriptor published for one runtime type. Address is the
/// static descriptor that Marshal's structure members read; it is never reflection metadata.
/// </summary>
public readonly record struct StructMarshallingLayout(CliTypeIdentity Type, ProgramNumber TypeId, ProgramNumber Address)
{
    public StructMarshallingLayout(CliTypeIdentity type, int typeId, int address)
        : this(type, new ProgramNumber(ProgramNumberKind.Type, typeId), new ProgramNumber(ProgramNumberKind.StructMarshallingData, address))
    {
    }

    /// <summary>
    /// The parameterless constructor PtrToStructure runs on a new instance, when the program creates
    /// structures by their runtime type and the type declares one; null otherwise.
    /// </summary>
    public MethodInstanceModel? Constructor { get; init; }

    /// <summary>Where a boxed value's payload starts, which a value type's constructor receives.</summary>
    public int PayloadOffset { get; init; }
}

/// <summary>Descriptors for the types Marshal's structure members can receive.</summary>
public interface IStructMarshallingSource
{
    ImmutableArray<StructMarshallingLayout> StructMarshalling { get; }
}

/// <summary>The allocated types RuntimeHelpers.GetUninitializedObject may create.</summary>
public interface IUninitializedObjectSource
{
    ImmutableArray<CliTypeIdentity> UninitializedObjectTypes { get; }
}

/// <summary>A source for layouts that publish no structure-marshalling or allocation data.</summary>
public sealed class EmptyRuntimeTypeDataSource : IStructMarshallingSource, IUninitializedObjectSource
{
    public static EmptyRuntimeTypeDataSource Instance { get; } = new();

    public ImmutableArray<StructMarshallingLayout> StructMarshalling => [];

    public ImmutableArray<CliTypeIdentity> UninitializedObjectTypes => [];
}
