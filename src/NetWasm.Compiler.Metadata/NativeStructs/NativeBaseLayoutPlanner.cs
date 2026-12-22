// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A formatted class lays out its base classes' fields first, as desktop .NET does; a base without layout other than object
// makes it no structure.
internal sealed class NativeBaseLayoutPlanner : INativeBaseLayoutPlanner
{
    private static readonly NativeStructLayout Empty = new(0, 1, [], Converts: false);

    private readonly INativeStructSource _structs;
    private readonly IMetadataIdentityBaseTypeResolver _baseTypes;

    public NativeBaseLayoutPlanner(
        INativeStructSource structs,
        IMetadataIdentityBaseTypeResolver baseTypes)
    {
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    }

    public NativeStructLayout? Plan(CliTypeIdentity type, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(pass);
        ArgumentNullException.ThrowIfNull(types);
        if (type.IsValueType || _baseTypes.GetBaseType(type) is not { } baseType || baseType.CanonicalName == "primitive:object")
            return Empty;
        if (types.Plan(baseType, pass) is { } inherited)
            return inherited;
        // A sequential or explicit class on a base without layout is a type desktop .NET cannot load.
        pass.InvalidBase |= _structs.Describe(baseType)?.Definition.LayoutKind == CliTypeLayoutKind.Auto;
        return null;
    }
}
