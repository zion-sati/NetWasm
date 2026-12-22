// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

internal sealed class NativeStructTypePlanner : INativeStructTypePlanner
{
    private readonly INativeStructSource _structs;
    private readonly INativeStructFieldsPlanner _fields;

    public NativeStructTypePlanner(
        INativeStructSource structs,
        INativeStructFieldsPlanner fields)
    {
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(pass);
        if (!type.IsValueType && !pass.Structure || type.Shape != CliTypeShape.Named ||
            _structs.Describe(type) is not { } described ||
            described.Definition is not { IsEnum: false, InlineArrayLength: 0 } definition ||
            definition.GenericArity != 0)
        {
            return null;
        }
        if (definition.LayoutKind == CliTypeLayoutKind.Auto)
        {
            // A class without layout is no structure; desktop .NET rejects it as a field or a type to marshal.
            pass.Rejected |= !type.IsValueType;
            return null;
        }
        if (!pass.Active.Add(type.CanonicalName))
            return null;
        var layout = _fields.Plan(type, definition, described.Fields, pass, this);
        pass.Active.Remove(type.CanonicalName);
        return layout;
    }
}
