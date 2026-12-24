// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata;

// Desktop .NET's blittable types: the integers, float and double, pointers, enums, and structs with sequential or
// explicit layout whose fields are all blittable. bool and char take conversion under runtime marshalling.
internal sealed class NativeBlittableTypeClassifier : INativeBlittableTypeClassifier
{
    private readonly ITypeDefinitionResolver _definitions;
    private readonly IFieldRepository _fields;

    public NativeBlittableTypeClassifier(ITypeDefinitionResolver definitions, IFieldRepository fields)
    {
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    }

    public bool IsBlittable(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return IsBlittable(type, []);
    }

    private bool IsBlittable(CliTypeIdentity type, HashSet<CliTypeIdentity> active)
    {
        type = type.Unmodified();
        if (type.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer)
        {
            return true;
        }
        if (type.Shape == CliTypeShape.Primitive)
        {
            return NativeAbiScalars.IsBlittable(type);
        }
        // What remains is a struct or enum, closed (a P/Invoke's signature has no generic parameters). A struct that
        // contains itself, which only malformed metadata has, is not blittable rather than walked forever.
        if (!type.IsValueType || !active.Add(type))
        {
            return false;
        }
        var definition = _definitions.ResolveTypeIdentity(type);
        var blittable = definition.IsEnum
            ? NativeAbiScalars.IsBlittable(definition.EnumUnderlyingType)
            : definition.LayoutKind != CliTypeLayoutKind.Auto && definition.Fields.Select(_fields.GetField)
                .Where(field => !field.IsStatic)
                .All(field => IsBlittable(field.SignatureType.Substitute(type.TypeArguments), active));
        active.Remove(type);
        return blittable;
    }
}
