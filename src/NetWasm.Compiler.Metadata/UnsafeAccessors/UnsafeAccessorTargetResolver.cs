// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal sealed class UnsafeAccessorTargetResolver : IUnsafeAccessorTargetResolver
{
    private readonly IUnsafeAccessorSignatureReader _signatures;
    private readonly ITypeDefinitionResolver _definitions;
    private readonly ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> _members;
    private readonly ITypeFinder _types;
    private readonly IMethodRepository _methods;
    private readonly IMetadataStackTypeResolver _stackTypes;
    private readonly IUnsafeAccessorTypeNameResolver _typeNames;

    public UnsafeAccessorTargetResolver(
        IUnsafeAccessorSignatureReader signatures,
        ITypeDefinitionResolver definitions,
        ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> members,
        ITypeFinder types,
        IMethodRepository methods,
        IMetadataStackTypeResolver stackTypes,
        IUnsafeAccessorTypeNameResolver typeNames)
    {
        _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _stackTypes = stackTypes ?? throw new ArgumentNullException(nameof(stackTypes));
        _typeNames = typeNames ?? throw new ArgumentNullException(nameof(typeNames));
        if (members.Count != Enum.GetValues<UnsafeAccessorMemberKind>().Length ||
            Enum.GetValues<UnsafeAccessorMemberKind>().Any(kind => !members.ContainsKey(kind)))
            throw new ArgumentException("Every accessor kind requires exactly one member resolver.", nameof(members));
    }

    public UnsafeAccessorBinding Resolve(MethodInstanceModel accessor)
    {
        ArgumentNullException.ThrowIfNull(accessor);
        var declaration = accessor.Definition.UnsafeAccessor ??
            throw new ArgumentException("The method is not an unsafe accessor declaration.", nameof(accessor));
        if (declaration.IsMalformed || !accessor.Definition.IsStatic ||
            !_members.TryGetValue((UnsafeAccessorMemberKind)declaration.Kind, out var members))
            return Failure(UnsafeAccessorFailure.BadImageFormat);

        var kind = (UnsafeAccessorMemberKind)declaration.Kind;
        var signature = _signatures.Read(accessor.Definition);
        var translations = declaration.TypeTranslations;
        if (translations is not null)
        {
            if (Translate(signature, translations, UnsafeAccessorTypeNameScope.Of(accessor), out var translated) is { } invalid)
                return Failure(invalid);
            signature = translated;
        }
        var resultType = Unmodified(signature.ReturnType);
        var isConstructor = kind == UnsafeAccessorMemberKind.Constructor;
        var isField = kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField;
        if (isConstructor
            ? resultType.StackKind == CliValueKind.Void || resultType.Shape == CliTypeShape.ManagedByReference ||
                !string.IsNullOrEmpty(declaration.Name)
            : signature.ParameterTypes.IsEmpty)
            return Failure(UnsafeAccessorFailure.BadImageFormat);

        if (isField && (signature.ParameterTypes.Length != 1 || resultType.Shape != CliTypeShape.ManagedByReference))
            return Failure(UnsafeAccessorFailure.BadImageFormat);

        var receiver = isConstructor ? resultType : Unmodified(signature.ParameterTypes[0]);
        var owner = receiver.Shape == CliTypeShape.ManagedByReference ? Unmodified(receiver.ElementType!) : receiver;
        // A type parameter owns no member; the CLR looks for a constructor on what it is instantiated with, through
        // the canonical form shared by reference types, and finds none.
        if (isConstructor && owner.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter)
            return Failure(UnsafeAccessorFailure.MissingMethod);
        if (owner.Shape is CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter or
            CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer ||
            owner.StackKind == CliValueKind.Void ||
            HasTypeParameterBeyond(owner, accessor.DeclaringType.TypeArguments.Length))
            return Failure(UnsafeAccessorFailure.BadImageFormat);

        if (owner.Shape is CliTypeShape.Array or CliTypeShape.SzArray)
            return ArrayMember(kind, owner, signature, accessor);

        var ownerDefinition = _definitions.ResolveTypeIdentity(owner);
        if (kind is UnsafeAccessorMemberKind.Method or UnsafeAccessorMemberKind.Field &&
            ownerDefinition.IsValueType && receiver.Shape != CliTypeShape.ManagedByReference)
            return Failure(UnsafeAccessorFailure.BadImageFormat);

        var name = isConstructor ? ".ctor" : declaration.NameSpecified ? declaration.Name ?? "" : accessor.Definition.Name;
        var match = members.Resolve(new(kind, name, accessor.Definition, signature, ownerDefinition));
        if (match is UnsafeAccessorMemberMatch.Failure failure)
            return Failure(failure.Kind);
        // A value type stored back is IL the CLR rejects before the call runs, whatever the receiver.
        if (translations is not null && TranslatedArgumentFailure(kind, signature, translations) is { } rejected)
            return Failure(rejected);
        if (translations is not null && (UndefinedReceiver(kind, signature, translations) ??
                UndefinedReturn(kind, signature, translations, accessor)) is { } undefined)
            return Failure(UnsafeAccessorFailure.PlatformNotSupported) with { Undefined = undefined };

        var closedOwner = _stackTypes.Resolve(owner, new(accessor.DeclaringType.TypeArguments, accessor.MethodArguments));
        var context = new CliGenericContext(closedOwner.TypeArguments, accessor.MethodArguments);
        return match switch
        {
            UnsafeAccessorMemberMatch.Method method => BindMethod(method.Definition),
            UnsafeAccessorMemberMatch.Field field => new UnsafeAccessorBinding.Field(new(
                field.Definition, closedOwner, _stackTypes.Resolve(field.Definition.SignatureType, context))),
            _ => throw new InvalidOperationException("The member resolver returned an invalid result."),
        };

        UnsafeAccessorBinding BindMethod(MethodDefinitionModel method)
        {
            var instance = new MethodInstanceModel(method, closedOwner, accessor.MethodArguments,
                _stackTypes.Resolve(method.Signature, context));
            return isConstructor ? new UnsafeAccessorBinding.Constructor(instance) : new UnsafeAccessorBinding.Method(instance);
        }
    }

    // An array introduces no method or field the CLR's accessor finds (unsafeaccessors.cpp, TrySetTargetMethod and
    // TrySetTargetField search the members a type introduces). It constructs an array through the constructors the
    // runtime gives each array type: int32 lengths, one for each single-dimensional level down a jagged array from the
    // first, or each dimension's length, or each dimension's lower bound and length, for a multidimensional one.
    private UnsafeAccessorBinding ArrayMember(UnsafeAccessorMemberKind kind, CliTypeIdentity array,
        MethodSignature<CliTypeIdentity> signature, MethodInstanceModel accessor)
    {
        if (kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField)
            return Failure(UnsafeAccessorFailure.MissingField);
        if (kind != UnsafeAccessorMemberKind.Constructor || !ArrayConstructs(array, signature.ParameterTypes))
            return Failure(UnsafeAccessorFailure.MissingMethod);
        return new UnsafeAccessorBinding.ArrayConstructor(
            _stackTypes.Resolve(array, new(accessor.DeclaringType.TypeArguments, accessor.MethodArguments)),
            signature.ParameterTypes.Length);
    }

    private static bool ArrayConstructs(CliTypeIdentity array, ImmutableArray<CliTypeIdentity> parameters)
    {
        foreach (var parameter in parameters)
        {
            if (!Unmodified(parameter).Equals(Int32)) return false;
        }
        if (array.Shape == CliTypeShape.Array)
            return parameters.Length == array.ArrayRank || parameters.Length == 2 * array.ArrayRank;
        var levels = 0;
        for (var level = array; level.Shape == CliTypeShape.SzArray; level = level.ElementType!) levels++;
        return parameters.Length >= 1 && parameters.Length <= levels;
    }

    // Each translated position stands for the type its UnsafeAccessorTypeAttribute names, so member matching
    // compares the target's signature with that type. The CLR checks the names in two passes
    // (unsafeaccessors.cpp, ProcessUnsafeAccessorTypeAttributes and then UpdateDeclarationSigWithTypes), failing at
    // the call: first each name in sequence order loads, names no value type and falls within the signature; then
    // each position is declared as its name requires (a byref to object for a byref, void* for a pointer, object for
    // the rest), and the return value is no byref.
    private UnsafeAccessorFailure? Translate(MethodSignature<CliTypeIdentity> signature,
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
            var declared = Unmodified(position == 0 ? returnType : parameters[position - 1]);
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
            Unmodified(declared.ElementType!).Equals(ObjectType),
        CliTypeShape.UnmanagedPointer => declared.Shape == CliTypeShape.UnmanagedPointer &&
            Unmodified(declared.ElementType!).StackKind == CliValueKind.Void,
        _ => declared.Equals(ObjectType),
    };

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

    // A generic definition named without arguments is instantiated over the accessor's class type parameters, which
    // may be fewer than the definition's; an owner that needs one beyond them is a type the CLR cannot load.
    private static bool HasTypeParameterBeyond(CliTypeIdentity type, int arity) => type.Shape switch
    {
        CliTypeShape.GenericTypeParameter => type.GenericParameterIndex >= arity,
        CliTypeShape.GenericInstantiation => type.TypeArguments.Any(argument => HasTypeParameterBeyond(argument, arity)),
        _ => type.ElementType is { } element && HasTypeParameterBeyond(element, arity),
    };

    private static readonly CliTypeIdentity ObjectType =
        CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    // The CLR's failure for an attribute it cannot read is the COMException its HRESULT maps to, with the message the
    // runtime gives that HRESULT.
    private const int InvalidAttributeBlob = unchecked((int)0x801311C2);
    private const string InvalidAttributeBlobMessage = "Known custom attribute blob has bad format. (0x801311C2)";

    private UnsafeAccessorBinding.Failure Failure(UnsafeAccessorFailure failure)
    {
        var exception = _types.FindType(failure switch
        {
            UnsafeAccessorFailure.AmbiguousMatch => "System.Reflection.AmbiguousMatchException",
            UnsafeAccessorFailure.FileNotFound => "System.IO.FileNotFoundException",
            UnsafeAccessorFailure.AttributeBlobFormat => "System.Runtime.InteropServices.COMException",
            _ => $"System.{failure}Exception",
        });
        ImmutableArray<CilOperand> arguments = failure == UnsafeAccessorFailure.AttributeBlobFormat
            ? [new CilOperand.UserString(InvalidAttributeBlobMessage), new CilOperand.ConstantI4(InvalidAttributeBlob)]
            : [];
        var constructor = exception.Methods.Select(_methods.GetMethod)
            .ContractMember(method => method.Name == ".ctor" && !method.IsStatic &&
                    method.Signature.ParameterTypes.SequenceEqual(arguments.Select(argument =>
                        argument is CilOperand.UserString ? CliValueKind.ManagedReference : CliValueKind.I4)),
                exception.FullName, ".ctor", arguments.IsEmpty ? "of no parameters" : "of a string and an int32");
        return new(new(constructor, CliTypeIdentity.FromDefinition(exception), [], constructor.Signature))
        {
            Arguments = arguments,
        };
    }

    private static CliTypeIdentity Unmodified(CliTypeIdentity type)
    {
        while (type.Shape == CliTypeShape.Modified)
            type = type.ElementType!;
        return type;
    }
}
