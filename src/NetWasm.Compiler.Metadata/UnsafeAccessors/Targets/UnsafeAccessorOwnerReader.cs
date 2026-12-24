// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorOwnerReader : IUnsafeAccessorOwnerReader
{
    public UnsafeAccessorOwner Read(UnsafeAccessorMemberKind kind, UnsafeAccessorDeclaration declaration,
        MethodSignature<CliTypeIdentity> signature, int arity)
    {
        var resultType = signature.ReturnType.Unmodified();
        var isConstructor = kind == UnsafeAccessorMemberKind.Constructor;
        var isField = kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField;
        if (isConstructor
            ? resultType.StackKind == CliValueKind.Void || resultType.Shape == CliTypeShape.ManagedByReference ||
                !string.IsNullOrEmpty(declaration.Name)
            : signature.ParameterTypes.IsEmpty)
            return new(resultType, resultType, UnsafeAccessorFailure.BadImageFormat);

        if (isField && (signature.ParameterTypes.Length != 1 || resultType.Shape != CliTypeShape.ManagedByReference))
            return new(resultType, resultType, UnsafeAccessorFailure.BadImageFormat);

        var receiver = isConstructor ? resultType : signature.ParameterTypes[0].Unmodified();
        var owner = receiver.Shape == CliTypeShape.ManagedByReference ? receiver.ElementType!.Unmodified() : receiver;
        // A type parameter owns no member; the CLR looks for a constructor on what it is instantiated with, through
        // the canonical form shared by reference types, and finds none.
        if (isConstructor && owner.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter)
            return new(receiver, owner, UnsafeAccessorFailure.MissingMethod);
        if (owner.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter or
            CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer ||
            owner.StackKind == CliValueKind.Void ||
            HasTypeParameterBeyond(owner, arity))
            return new(receiver, owner, UnsafeAccessorFailure.BadImageFormat);
        return new(receiver, owner);
    }

    // A generic definition named without arguments is instantiated over the accessor's class type parameters, which
    // may be fewer than the definition's; an owner that needs one beyond them is a type the CLR cannot load.
    private static bool HasTypeParameterBeyond(CliTypeIdentity type, int arity) => type.Shape switch
    {
        CliTypeShape.GenericTypeParameter => type.GenericParameterIndex >= arity,
        CliTypeShape.GenericInstantiation => type.TypeArguments.Any(argument => HasTypeParameterBeyond(argument, arity)),
        _ => type.ElementType is { } element && HasTypeParameterBeyond(element, arity),
    };
}
