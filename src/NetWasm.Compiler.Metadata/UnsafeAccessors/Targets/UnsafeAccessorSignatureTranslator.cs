// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorSignatureTranslator(IUnsafeAccessorTypeNameResolver typeNames)
    : IUnsafeAccessorSignatureTranslator
{
    private static readonly CliTypeIdentity ObjectType =
        CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private readonly IUnsafeAccessorTypeNameResolver _typeNames = typeNames ?? throw new ArgumentNullException(nameof(typeNames));

    // Each translated position stands for the type its UnsafeAccessorTypeAttribute names, so member matching
    // compares the target's signature with that type. The CLR checks the names in two passes
    // (unsafeaccessors.cpp, ProcessUnsafeAccessorTypeAttributes and then UpdateDeclarationSigWithTypes), failing at
    // the call: first each name in sequence order loads, names no value type and falls within the signature; then
    // each position is declared as its name requires (a byref to object for a byref, void* for a pointer, object for
    // the rest), and the return value is no byref.
    public UnsafeAccessorFailure? Translate(MethodSignature<CliTypeIdentity> signature,
        UnsafeAccessorTypeTranslations translations, UnsafeAccessorTypeNameScope scope,
        out MethodSignature<CliTypeIdentity> translated)
    {
        translated = signature;
        var named = new CliTypeIdentity?[translations.PositionCount];
        var unreadable = translations.UnreadableNames;
        var nextUnreadable = 0;
        for (var position = 0; position < named.Length; position++)
        {
            if (nextUnreadable < unreadable.Length && unreadable[nextUnreadable].Position == position)
                return unreadable[nextUnreadable].Error == UnsafeAccessorTypeNameError.Overflow
                    ? UnsafeAccessorFailure.Overflow
                    : UnsafeAccessorFailure.AttributeBlobFormat;
            if (position >= translations.Names.Length || translations.Names[position] is not { } name) continue;
            var result = _typeNames.Resolve(name, scope);
            if (result.Failure is { } failure) return failure;
            var type = result.Type!;
            if (type.IsValueType && type.Shape is not (CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer))
                return UnsafeAccessorFailure.NotSupported;
            if (position > signature.ParameterTypes.Length) return UnsafeAccessorFailure.BadImageFormat;
            named[position] = type;
        }

        var returnType = signature.ReturnType;
        var parameters = signature.ParameterTypes.ToBuilder();
        for (var position = 0; position < named.Length; position++)
        {
            if (named[position] is not { } type) continue;
            var declared = (position == 0 ? returnType : parameters[position - 1]).Unmodified();
            if (position == 0 && declared.Shape == CliTypeShape.ManagedByReference) return UnsafeAccessorFailure.NotSupported;
            if (!Declares(declared, type)) return UnsafeAccessorFailure.BadImageFormat;
            if (position == 0) returnType = type;
            else parameters[position - 1] = type;
        }
        translated = new MethodSignature<CliTypeIdentity>(signature.Header, returnType,
            signature.RequiredParameterCount, signature.GenericParameterCount, parameters.ToImmutable());
        return null;
    }

    private static bool Declares(CliTypeIdentity declared, CliTypeIdentity named) => named.Shape switch
    {
        CliTypeShape.ManagedByReference => declared.Shape == CliTypeShape.ManagedByReference &&
            declared.ElementType!.Unmodified().Equals(ObjectType),
        CliTypeShape.UnmanagedPointer => declared.Shape == CliTypeShape.UnmanagedPointer &&
            declared.ElementType!.Unmodified().StackKind == CliValueKind.Void,
        _ => declared.Equals(ObjectType),
    };
}
