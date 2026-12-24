// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

internal sealed class NativeStructFieldsPlanner : INativeStructFieldsPlanner
{
    private const int StringFormatMask = 0x30000;
    private const int UnicodeClass = 0x10000;

    private readonly INativeBaseLayoutPlanner _bases;
    private readonly INativeFieldPlanner _fieldKinds;
    private readonly ISingleNativeScalarFinder _scalars;

    public NativeStructFieldsPlanner(
        INativeBaseLayoutPlanner bases,
        INativeFieldPlanner fieldKinds,
        ISingleNativeScalarFinder scalars)
    {
        _bases = bases ?? throw new ArgumentNullException(nameof(bases));
        _fieldKinds = fieldKinds ?? throw new ArgumentNullException(nameof(fieldKinds));
        _scalars = scalars ?? throw new ArgumentNullException(nameof(scalars));
    }

    public NativeStructLayout? Plan(CliTypeIdentity type, TypeDefinitionModel definition, ImmutableArray<FieldDefinitionModel> fields,
        NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(pass);
        ArgumentNullException.ThrowIfNull(types);
        if (_bases.Plan(type, pass, types) is not { } inherited)
            return null;
        var unicode = (definition.Attributes & StringFormatMask) == UnicodeClass;
        var pack = definition.PackingSize;
        var start = inherited.Size;
        var offset = start;
        var end = start;
        var alignment = inherited.Alignment;
        var converts = !type.IsValueType;
        var transforms = false;
        var planned = ImmutableArray.CreateBuilder<NativeStructField>(inherited.Fields.Length + fields.Length);
        planned.AddRange(inherited.Fields);
        foreach (var field in fields)
        {
            var inline = pass.Structure && field.MarshalAsSizeConst is not null;
            if (field.HasComplexMarshalAs && !inline || _fieldKinds.Plan(new(field, unicode), pass, types) is not { } native)
                return null;
            var fieldAlignment = pack == 0 ? native.Alignment : Math.Min(pack, native.Alignment);
            var at = definition.LayoutKind == CliTypeLayoutKind.Explicit
                ? field.ExplicitOffset is { } explicitOffset ? start + explicitOffset : -1
                : Align(offset, fieldAlignment);
            if (at < 0)
                return null;
            planned.Add(native.Field with { Offset = at });
            offset = at + native.Field.Size;
            end = Math.Max(end, offset);
            alignment = Math.Max(alignment, fieldAlignment);
            converts |= native.Field.Conversion is not null || native.Field.Nested is not null ||
                native.Field.Reference is not null;
            // A UTF-16 char keeps its bytes, so only a boolean, an ANSI char, a nested struct that changes or a
            // reference makes the native copy's bytes differ.
            transforms |= native.Field.Conversion is { Conversion: not NativeScalarConversion.None } ||
                native.Field.Nested is { CopiesWhole: false } || native.Field.Reference is not null;
        }
        var size = Align(Math.Max(end, definition.DeclaredSize), alignment);
        var layout = new NativeStructLayout(size, alignment, planned.ToImmutable(), converts)
        {
            CopiesWhole = type.IsValueType && converts && !transforms,
        };
        return layout with { Scalar = type.IsValueType ? _scalars.Find(layout) : null };
    }

    private static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;
}
