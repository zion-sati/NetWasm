// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

// Where a struct's definition and instance fields come from: the assembly being read, or the whole compilation.
public interface INativeStructSource
{
    // The definition of a value type or a delegate type and its instance fields in declaration order, or null when they cannot be
    // read here.
    (TypeDefinitionModel Definition, ImmutableArray<FieldDefinitionModel> Fields)? Describe(CliTypeIdentity type);
}

// A struct as desktop .NET's runtime marshalling lays it out natively on Unix, for a target's pointer size: each field
// in declaration order (or at its FieldOffset) at its native size and C alignment, capped by the struct's Pack; a bool
// as a 4-byte BOOL or, with [MarshalAs(U1 or I1)], a byte; a char as a UTF-16 code unit when the struct's CharSet is
// Unicode or the field says U2 or I2, and otherwise as one ANSI byte; a nested struct by its own native layout.
// Converts: some field converts, so a stub passes the struct through its native copy and copies it field by field.
internal sealed record NativeStructLayout(int Size, int Alignment, ImmutableArray<NativeStructField> Fields, bool Converts)
{
    // The scalar the Wasm C ABI passes the struct as, when one scalar at offset 0 fills it; null passes it indirectly.
    public CliTypeIdentity? Scalar { get; init; }

    // A struct that converts only through UTF-16 chars, whose native copy holds the managed value's bytes. Desktop .NET
    // copies such a struct whole where another holds it, so a fixed buffer of UTF-16 chars copies every element, while
    // a stub still passes it through its native copy, since the C ABI takes no char.
    public bool CopiesWhole { get; init; }
}

// One field of a native struct layout: copied as its managed type (Conversion and Nested null, or Nested CopiesWhole),
// converted as a bool or char (Conversion), or copied field by field as a nested struct that converts (Nested).
internal sealed record NativeStructField(
    FieldDefinitionModel Field, CliTypeIdentity Type, int Offset, int Size, NativeScalarForm? Conversion,
    NativeStructLayout? Nested)
{
    // A reference field: in a stub's struct a delegate or a string by its pointer, and in a structure Marshal's members convert
    // also an inline string or array.
    public NativeReference? Reference { get; init; }
}

// How Marshal's structure members convert a reference field: a string as a pointer to a native copy (UTF-8, as ANSI
// and LPUTF8Str are on Unix, or UTF-16) or inline in Count characters (ByValTStr); a delegate as a function pointer;
// an array inline in Count elements of Element (ByValArray), copied, as native booleans of ElementSize bytes, or as
// ANSI characters, as structures laid out by their own layout (Element the structure), or as an enum's underlying
// values (Element the enum); a formatted class inline,
// laid out as its own structure (Element the class); a SafeHandle or a CriticalHandle as its handle, which desktop
// .NET writes only for a CriticalHandle and never reads back.
internal sealed record NativeReference(NativeReferenceKind Kind, int Count = 0, CliTypeIdentity? Element = null,
    int ElementSize = 0);

internal enum NativeReferenceKind
{
    Utf8Pointer,
    Utf16Pointer,
    Utf8Inline,
    Utf16Inline,
    Delegate,
    ArrayCopy,
    ArrayBoolean,
    ArrayAnsi,
    SafeHandle,
    CriticalHandle,
    EmbeddedClass,
    ArrayStructure,
    ArrayEnum,
}

// A structure Marshal's structure members can convert (Layout), or why it cannot: Rejected when desktop .NET's
// marshalling rejects one of its fields (an object, an array without ByValArray, a StringBuilder, a class without
// layout); InvalidBase when a formatted class derives from a class without layout, which desktop .NET cannot load;
// otherwise a field NetWasm does not convert yet.
internal sealed record NativeStructurePlan(NativeStructLayout? Layout, bool Rejected)
{
    public bool InvalidBase { get; init; }
}
