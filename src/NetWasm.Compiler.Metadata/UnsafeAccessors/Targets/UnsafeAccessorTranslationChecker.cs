// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorTranslationChecker(IMetadataStackTypeResolver stackTypes) : IUnsafeAccessorTranslationChecker
{
    private readonly IMetadataStackTypeResolver _stackTypes = stackTypes ?? throw new ArgumentNullException(nameof(stackTypes));

    public UnsafeAccessorTranslationIssue? Check(UnsafeAccessorMemberKind kind, MethodSignature<CliTypeIdentity> signature,
        UnsafeAccessorTypeTranslations translations, MethodInstanceModel accessor)
    {
        // A value type stored back is IL the CLR rejects before the call runs, whatever the receiver.
        if (TranslatedArgumentFailure(kind, signature, translations) is { } rejected) return new(rejected);
        return (UndefinedReceiver(kind, signature, translations) ??
                UndefinedReturn(kind, signature, translations, accessor)) is { } undefined
            ? new(UnsafeAccessorFailure.PlatformNotSupported, undefined)
            : null;
    }

    // The CLR's accessor checks each translated argument it passes on (unsafeaccessors.cpp, EmitTypeCheck): it reads
    // a byref's object into a local of the named type and passes the local's address. For a byref receiver of a class
    // the target then takes the local's address as its object, so desktop reads and writes the wrong memory or
    // crashes; a field accessor with an In receiver of a value type returns a reference into the local, which the
    // next call overwrites. NetWasm throws PlatformNotSupportedException at the call instead, and NW1025 warns.
    private static string? UndefinedReceiver(UnsafeAccessorMemberKind kind, MethodSignature<CliTypeIdentity> signature,
        UnsafeAccessorTypeTranslations translations)
    {
        if (kind is not (UnsafeAccessorMemberKind.Method or UnsafeAccessorMemberKind.Field) ||
            translations.Parameter(0) is null ||
            signature.ParameterTypes[0] is not { Shape: CliTypeShape.ManagedByReference } receiver)
            return null;
        if (!receiver.ElementType!.IsValueType)
            return "its UnsafeAccessorTypeAttribute byref receiver of a class passes the address of the accessor's " +
                "local as the object";
        return kind == UnsafeAccessorMemberKind.Field && translations.IsIn(0)
            ? "its UnsafeAccessorTypeAttribute in receiver of a value type returns a reference into the accessor's " +
                "local copy"
            : null;
    }

    // The CLR's accessor stores a translated byref's local back through the caller's byref after the call, unless the
    // parameter is marked In. For a value type that store is IL its JIT rejects.
    private static UnsafeAccessorFailure? TranslatedArgumentFailure(UnsafeAccessorMemberKind kind,
        MethodSignature<CliTypeIdentity> signature, UnsafeAccessorTypeTranslations translations)
    {
        var first = kind is UnsafeAccessorMemberKind.StaticMethod or UnsafeAccessorMemberKind.StaticField ? 1 : 0;
        for (var index = first; index < signature.ParameterTypes.Length; index++)
        {
            if (translations.Parameter(index) is null) continue;
            var type = signature.ParameterTypes[index];
            if (type.Shape == CliTypeShape.ManagedByReference && type.ElementType!.IsValueType && !translations.IsIn(index))
                return UnsafeAccessorFailure.InvalidProgram;
            // Its check of an argument whose name is a bare type parameter, or a byref of one, is IL the JIT rejects.
            if ((type.Shape == CliTypeShape.ManagedByReference ? type.ElementType! : type).Shape is
                CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter)
                return UnsafeAccessorFailure.InvalidProgram;
        }
        return null;
    }

    // A translated return value named by a bare type parameter is returned as the object it is declared: when the
    // instantiation makes it a value type, desktop returns the value's bits as an object reference. NetWasm throws
    // PlatformNotSupportedException at the call instead, and NW1025 warns.
    private string? UndefinedReturn(UnsafeAccessorMemberKind kind, MethodSignature<CliTypeIdentity> signature,
        UnsafeAccessorTypeTranslations translations, MethodInstanceModel accessor) =>
        kind is UnsafeAccessorMemberKind.Method or UnsafeAccessorMemberKind.StaticMethod &&
        translations.Return is not null &&
        signature.ReturnType.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter &&
        _stackTypes.Resolve(signature.ReturnType, new(accessor.DeclaringType.TypeArguments, accessor.MethodArguments)).IsValueType
            ? "its UnsafeAccessorTypeAttribute return value names a type parameter that this instantiation makes a " +
                "value type, which desktop returns as an object reference"
            : null;
}
