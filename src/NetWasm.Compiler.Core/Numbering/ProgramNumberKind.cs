// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Numbering;

/// <summary>What a <see cref="ProgramNumber"/> is the number of. Within a kind, a number names one thing of the program.</summary>
public enum ProgramNumberKind : byte
{
    Type,
    // The last of the types derived from a type, the type itself if none is.
    LastSubtype,
    StaticField,
    StringLiteral,
    TypeObject,
    TypeTable,
    TypeObjectCache,
    MethodDescriptor,
    FieldDescriptor,
    ExceptionObject,
    InitializerGuard,
    ExceptionClauses,
    EnumData,
    StructMarshallingData,
    StringLiteralsStart,
    StringLiteralsEnd,
    TracedMethod,
    TracedLocation,
    TableSlot,
}
