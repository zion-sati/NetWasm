// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A reference field of a structure, by its kind, as desktop .NET's runtime marshalling converts it on Unix.
internal sealed class NativeReferenceFieldPlanner : INativeFieldPlanner
{
    private readonly INativeFieldPlanner _strings;
    private readonly INativeFieldPlanner _arrays;
    private readonly INativeFieldPlanner _classes;

    public NativeReferenceFieldPlanner(
        INativeFieldPlanner strings,
        INativeFieldPlanner arrays,
        INativeFieldPlanner classes)
    {
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _classes = classes ?? throw new ArgumentNullException(nameof(classes));
    }

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        var type = field.Type;
        if (type.CanonicalName == "primitive:string")
            return _strings.Plan(field, pass, types);
        if (type.Shape == CliTypeShape.SzArray)
            return _arrays.Plan(field, pass, types);
        if (type.CanonicalName == "primitive:object")
        {
            pass.Rejected = true;
            return null;
        }
        return type.Shape == CliTypeShape.Named || type is { Shape: CliTypeShape.GenericInstantiation, IsValueType: false }
            ? _classes.Plan(field, pass, types)
            : null;
    }
}
