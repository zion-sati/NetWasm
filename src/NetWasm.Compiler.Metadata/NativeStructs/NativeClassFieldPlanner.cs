// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A delegate as a function pointer, a SafeHandle or CriticalHandle as its handle, and a formatted class inline.
internal sealed class NativeClassFieldPlanner : INativeFieldPlanner
{
    private readonly INativeStructSource _structs;
    private readonly IMetadataIdentityBaseTypeResolver _baseTypes;

    public NativeClassFieldPlanner(
        INativeStructSource structs,
        IMetadataIdentityBaseTypeResolver baseTypes)
    {
        _structs = structs ?? throw new ArgumentNullException(nameof(structs));
        _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    }

    public PlannedNativeField? Plan(NativeFieldDeclaration field, NativeStructPass pass, INativeStructTypePlanner types)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(pass);
        ArgumentNullException.ThrowIfNull(types);
        var type = field.Type;
        if (type.FullName == "System.Text.StringBuilder")
        {
            pass.Rejected = true;
            return null;
        }
        if (PointerKind(type) is { } kind)
        {
            // Desktop .NET refuses a generic delegate type.
            if (kind == NativeReferenceKind.Delegate && type.Shape == CliTypeShape.GenericInstantiation)
            {
                pass.Rejected = true;
                return null;
            }
            return field.Planned(pass.PointerSize, pass.PointerSize, new(kind));
        }
        // A class without layout, or an interface, is a field desktop .NET rejects; a formatted class embeds inline, at
        // its own layout's size and alignment.
        if (_structs.Describe(type) is not { Definition: var described })
            return null;
        if (described.IsInterface || described.LayoutKind == CliTypeLayoutKind.Auto)
        {
            pass.Rejected = true;
            return null;
        }
        return types.Plan(type, pass) is { } embedded
            ? field.Planned(embedded.Size, embedded.Alignment, new(NativeReferenceKind.EmbeddedClass, Element: type))
            : null;
    }

    private NativeReferenceKind? PointerKind(CliTypeIdentity type)
    {
        for (CliTypeIdentity? ancestor = type; ancestor is not null; ancestor = _baseTypes.GetBaseType(ancestor))
        {
            switch (ancestor.FullName)
            {
                case "System.Delegate" or "System.MulticastDelegate":
                    return NativeReferenceKind.Delegate;
                case "System.Runtime.InteropServices.SafeHandle":
                    return NativeReferenceKind.SafeHandle;
                case "System.Runtime.InteropServices.CriticalHandle":
                    return NativeReferenceKind.CriticalHandle;
            }
        }
        return null;
    }
}
