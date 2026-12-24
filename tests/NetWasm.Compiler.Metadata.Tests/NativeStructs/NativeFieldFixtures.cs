// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

// Fields, layouts and stand-in planners for the tests of a native layout's planners.
internal static class NativeFieldFixtures
{
    public static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    public static readonly CliTypeIdentity Utf16 = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false);
    public static readonly CliTypeIdentity AnyObject = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, false);

    public static CliTypeIdentity Class(string name, string typeNamespace = "Native") =>
        CliTypeIdentity.Named(NativeStructSource.Assembly, typeNamespace, name, false);

    public static CliTypeIdentity Struct(string name) => CliTypeIdentity.Named(NativeStructSource.Assembly, "Native", name, true);

    public static NativeStructPass Pass(int pointerSize = 4, bool structure = true) => new(pointerSize, structure);

    public static FieldDefinitionModel Field(CliTypeIdentity type, UnmanagedType? marshalAs = null, int? count = null,
        UnmanagedType? subtype = null, int? offset = null, bool complex = false) =>
        new(new(NativeStructSource.Assembly, 0x04000001), new(NativeStructSource.Assembly, 0x02000001), "Item", type, false)
        {
            MarshalAs = marshalAs,
            MarshalAsSizeConst = count,
            MarshalAsArraySubType = subtype,
            ExplicitOffset = offset,
            HasComplexMarshalAs = complex,
        };

    public static NativeFieldDeclaration Declared(CliTypeIdentity type, UnmanagedType? marshalAs = null, bool unicode = false,
        int? count = null, UnmanagedType? subtype = null) => new(Field(type, marshalAs, count, subtype), unicode);

    public static NativeStructLayout Layout(int size, int alignment, bool converts = false, params NativeStructField[] fields) =>
        new(size, alignment, [.. fields], converts);

    // What a planner made of a field: its reference's kind, count and element size, its size and its alignment.
    public static (NativeReferenceKind Kind, int Count, int ElementSize, int Size, int Alignment)? Reference(PlannedNativeField? planned) =>
        planned is { Field: { Reference: { } reference } field, Alignment: var alignment }
            ? (reference.Kind, reference.Count, reference.ElementSize, field.Size, alignment)
            : null;
}

// Plans every type as one layout, and records which it was asked for.
internal sealed class FixedTypePlanner(NativeStructLayout? layout) : INativeStructTypePlanner
{
    public List<CliTypeIdentity> Asked { get; } = [];

    public NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass)
    {
        Asked.Add(type);
        return layout;
    }
}

// Plans every field as one result, and records its declarations.
internal sealed class FixedFieldPlanner(PlannedNativeField? planned) : INativeFieldPlanner
{
    public List<NativeFieldDeclaration> Asked { get; } = [];

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        Asked.Add(field);
        return planned;
    }
}
