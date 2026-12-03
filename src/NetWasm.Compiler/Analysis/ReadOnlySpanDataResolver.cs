// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReadOnlySpanDataResolver(ITypeDefinitionResolver typeDefinitions) : IReadOnlySpanDataResolver
{
    public CilOperand.ReadOnlySpanData? Resolve(
        MethodInstanceModel? target,
        FieldInstanceModel field)
    {
        if (target is null)
        {
            return null;
        }

        var coreAssembly = target.Definition.Key.Assembly;
        if (!coreAssembly.Equals(target.DeclaringType.Assembly))
        {
            return null;
        }
        if (target.DeclaringType.FullName !=
            "System.Runtime.CompilerServices.RuntimeHelpers")
        {
            return null;
        }
        if (target.Definition.Name != "CreateSpan")
        {
            return null;
        }
        if (!target.Definition.IsStatic)
        {
            return null;
        }
        if (!target.Definition.IsPublic)
        {
            return null;
        }
        if (target.Definition.GenericArity != 1)
        {
            return null;
        }
        if (target.MethodArguments.Length != 1)
        {
            return null;
        }
        var elementType = target.MethodArguments[0];
        if (elementType.ContainsGenericParameters)
        {
            return null;
        }
        if (target.Signature.ParameterSignatureTypes.Length != 1)
        {
            return null;
        }
        var handleType = target.Signature.ParameterSignatureTypes[0];
        if (!coreAssembly.Equals(handleType.Assembly))
        {
            return null;
        }
        if (handleType.FullName != "System.RuntimeFieldHandle")
        {
            return null;
        }
        var returnType = target.Signature.ReturnSignatureType;
        if (!TryGetReadOnlySpanElement(returnType, out var returnElement))
        {
            return null;
        }
        if (!coreAssembly.Equals(returnType.ElementType!.Assembly))
        {
            return null;
        }
        if (!elementType.Equals(returnElement))
        {
            return null;
        }
        if (!TryGetElementSize(elementType, typeDefinitions, out var elementSize))
        {
            return null;
        }
        if (!field.Definition.IsStatic)
        {
            return null;
        }
        if (field.Definition.InitialData.IsDefaultOrEmpty)
        {
            return null;
        }
        if (field.Definition.InitialData.Length % elementSize != 0)
        {
            return null;
        }

        return new(
            field,
            returnType,
            elementType,
            field.Definition.InitialData.Length / elementSize);
    }

    internal static bool TryGetReadOnlySpanElement(
        CliTypeIdentity type,
        out CliTypeIdentity elementType)
    {
        if (type.Shape == CliTypeShape.GenericInstantiation &&
            type.ElementType!.FullName == "System.ReadOnlySpan`1" &&
            type.TypeArguments.Length == 1)
        {
            elementType = type.TypeArguments[0];
            return true;
        }

        elementType = null!;
        return false;
    }

    // The size of a constant span's element: a primitive's, or an enum's underlying primitive's. Roslyn reads an enum's
    // constant elements from data as it does its underlying type's (RuntimeHelpers.CreateSpan<TEnum>). The enum is a
    // type argument, decoded from a reference when it is another assembly's (CoreLib's DayOfWeek), so its underlying
    // type comes from its definition (StackStorageTypes); read from the identity, such a span threw
    // PlatformNotSupportedException from CreateSpan.
    internal static bool TryGetElementSize(CliTypeIdentity type, ITypeDefinitionResolver typeDefinitions, out int size) =>
        TryGetPrimitiveSize(type, out size) ||
        type.IsValueType && StackStorageTypes.Of(type, typeDefinitions) is { Shape: CliTypeShape.Primitive } storage &&
        TryGetPrimitiveSize(storage, out size);

    internal static bool TryGetPrimitiveSize(CliTypeIdentity type, out int size)
    {
        size = type.CanonicalName switch
        {
            "primitive:bool" or "primitive:i1" or "primitive:u1" => 1,
            "primitive:char" or "primitive:i2" or "primitive:u2" => 2,
            "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
            "primitive:i8" or "primitive:u8" or "primitive:f8" => 8,
            _ => 0,
        };
        return size != 0;
    }
}
