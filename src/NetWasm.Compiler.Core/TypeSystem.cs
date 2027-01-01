// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core;

public enum CliValueKind
{
    Void,
    I4,
    I8,
    F4,
    F8,
    NativeInt,
    ManagedReference,
    ValueType,
    ManagedAddress,
    Unknown,
    // Vector128<T> and Vector<T>: 16 bytes in a Wasm v128 value.
    V128,
}

public enum CliTypeShape
{
    Primitive,
    Named,
    SzArray,
    Array,
    GenericInstantiation,
    GenericTypeParameter,
    GenericMethodParameter,
    ManagedByReference,
    UnmanagedPointer,
    FunctionPointer,
    Modified,
}

/// <summary>
/// The structural CLI identity of a signature type. This is deliberately
/// separate from <see cref="CliValueKind"/>, which describes only the value's
/// current Wasm stack representation.
/// </summary>
public sealed class CliTypeIdentity : IEquatable<CliTypeIdentity>
{
    private CliTypeIdentity(
        string canonicalName,
        CliTypeShape shape,
        CliValueKind stackKind,
        bool isValueType,
        CliTypeIdentity? elementType = null,
        ImmutableArray<CliTypeIdentity> typeArguments = default,
        int genericParameterIndex = -1,
        int arrayRank = 0,
        AssemblyIdentity? assembly = null,
        string? fullName = null,
        CliTypeIdentity? stackStorageType = null,
        CliFunctionPointerSignature? functionPointerSignature = null,
        CliTypeIdentity? customModifier = null,
        bool isRequiredModifier = false)
    {
        CanonicalName = canonicalName;
        // Identities key the compiler's hottest dictionaries; hashing the canonical name, which
        // for a generic instantiation is long, on every lookup cost more than the lookup.
        _hashCode = StringComparer.Ordinal.GetHashCode(canonicalName);
        Shape = shape;
        StackKind = stackKind;
        IsValueType = isValueType;
        ElementType = elementType;
        TypeArguments = typeArguments.IsDefault
            ? []
            : typeArguments;
        GenericParameterIndex = genericParameterIndex;
        ArrayRank = arrayRank;
        Assembly = assembly;
        FullName = fullName;
        StackStorageType = stackStorageType;
        FunctionPointerSignature = functionPointerSignature;
        CustomModifier = customModifier;
        IsRequiredModifier = isRequiredModifier;
    }

    private readonly int _hashCode;

    // The dense number a numbering of identities (a compile's type pair memo) gave this identity, kept here so that
    // numbering reads it without a lookup of its own. The high half names the numbering, so a number another numbering
    // left reads as absent; one 64-bit write publishes both halves.
    private long _number;

    // The identities made from this one, the newest first. A type has few: a program names it as an array, a reference or
    // a pointer, and gives it one storage.
    private DerivedIdentity? _derived;

    public string CanonicalName { get; }
    public CliTypeShape Shape { get; }
    public CliValueKind StackKind { get; }

    public bool HasRuntimeStorage => StackKind != CliValueKind.Void;
    public bool IsValueType { get; }
    public CliTypeIdentity? ElementType { get; }
    public ImmutableArray<CliTypeIdentity> TypeArguments { get; }
    public int GenericParameterIndex { get; }
    public int ArrayRank { get; }
    public AssemblyIdentity? Assembly { get; }
    public string? FullName { get; }

    // The type's full name when CoreLib declares it, else null. A rule about one of the runtime's own types matches this
    // name, so a program's or library's type of the same name (its own System.Math, a System.MathF polyfill) never
    // passes for it.
    public string? CoreLibFullName => CoreLibrary.Declares(this) ? FullName : null;

    public CliTypeIdentity? StackStorageType { get; }
    public CliFunctionPointerSignature? FunctionPointerSignature { get; }
    public CliTypeIdentity? CustomModifier { get; }
    public bool IsRequiredModifier { get; }

    // The types this one is built from: a generic instantiation's arguments, or the element type of an array, a
    // reference, a pointer or a modified type; none for any other shape.
    public ImmutableArray<CliTypeIdentity> Components => Shape switch
    {
        CliTypeShape.GenericInstantiation => TypeArguments,
        CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
            CliTypeShape.UnmanagedPointer or CliTypeShape.Modified => [ElementType!],
        _ => [],
    };

    // The type with its custom modifiers removed. A method, not a property: a record prints its properties, and an
    // unmodified type would print itself.
    public CliTypeIdentity Unmodified()
    {
        var type = this;
        while (type.Shape == CliTypeShape.Modified) type = type.ElementType!;
        return type;
    }

    public bool ContainsGenericParameters => Shape switch
    {
        CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter => true,
        CliTypeShape.SzArray or CliTypeShape.Array or CliTypeShape.ManagedByReference or
            CliTypeShape.UnmanagedPointer or CliTypeShape.Modified => ElementType!.ContainsGenericParameters,
        CliTypeShape.FunctionPointer =>
            FunctionPointerSignature!.Signature.ReturnSignatureType.ContainsGenericParameters ||
            FunctionPointerSignature.Signature.ParameterSignatureTypes.Any(type => type.ContainsGenericParameters),
        CliTypeShape.GenericInstantiation =>
            TypeArguments.Any(argument => argument.ContainsGenericParameters),
        _ => false,
    };

    public static CliTypeIdentity FromStackKind(CliValueKind kind) => kind switch
    {
        CliValueKind.Void => Primitive("void", CliValueKind.Void),
        CliValueKind.I4 => Primitive("i4", CliValueKind.I4),
        CliValueKind.I8 => Primitive("i8", CliValueKind.I8),
        CliValueKind.F4 => Primitive("f4", CliValueKind.F4),
        CliValueKind.F8 => Primitive("f8", CliValueKind.F8),
        CliValueKind.NativeInt => Primitive("nativeint", CliValueKind.NativeInt),
        CliValueKind.ManagedReference => Primitive(
            "object", CliValueKind.ManagedReference, isValueType: false),
        CliValueKind.ValueType => Named(
            new AssemblyIdentity("<unknown>"), "", "value", isValueType: true),
        CliValueKind.ManagedAddress => ManagedByReference(
            Named(new AssemblyIdentity("<unknown>"), "", "value", isValueType: true)),
        CliValueKind.Unknown => GenericParameter(method: false, 0),
        CliValueKind.V128 => new(
            "[<unknown>]v128", CliTypeShape.Named, CliValueKind.V128, isValueType: true,
            assembly: new AssemblyIdentity("<unknown>"), fullName: "v128"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    // Primitives are a handful of identities the compiler asks for constantly, so each is made
    // once and shared. A new one replaces the map by compare-and-swap.
    private static ImmutableDictionary<(string Name, CliValueKind StackKind, bool IsValueType), CliTypeIdentity>
        s_primitives = ImmutableDictionary<(string, CliValueKind, bool), CliTypeIdentity>.Empty;

    public static CliTypeIdentity Primitive(
        string name,
        CliValueKind stackKind,
        bool isValueType = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (stackKind == CliValueKind.ManagedReference && isValueType)
        {
            throw new ArgumentException("A primitive on the reference stack is a reference type.", nameof(isValueType));
        }
        return Volatile.Read(ref s_primitives).TryGetValue((name, stackKind, isValueType), out var shared)
            ? shared
            : ImmutableInterlocked.GetOrAdd(
                ref s_primitives,
                (name, stackKind, isValueType),
                static key => new CliTypeIdentity(
                    $"primitive:{key.Item1}",
                    CliTypeShape.Primitive,
                    key.Item2,
                    key.Item3));
    }

    // Identities are immutable and every factory is a function of its inputs, so equal inputs
    // share one identity. Named types are keyed by value; instantiations and function pointers
    // by the identities they are made from, so a cached identity is exactly the one the factory would build;
    // every other shape is kept by the identity it is made from (see Derivation).
    // Each compile makes the same identities millions of times; sharing them removes most of
    // the allocation and the canonical names built for them.
    private static readonly ConcurrentDictionary<(string Assembly, string Namespace, string Name, bool IsValueType), CliTypeIdentity>
        s_named = new();
    private static readonly ConcurrentDictionary<TypeInstantiationKey, CliTypeIdentity> s_instantiations = new();
    private static readonly ConcurrentDictionary<FunctionPointerKey, CliTypeIdentity> s_functionPointers = new();

    // The first type and method parameter; the others are made from them.
    private static readonly CliTypeIdentity s_firstTypeParameter = CreateParameter(method: false, 0);
    private static readonly CliTypeIdentity s_firstMethodParameter = CreateParameter(method: true, 0);

    public static CliTypeIdentity Named(
        AssemblyIdentity assembly,
        string @namespace,
        string name,
        bool isValueType)
    {
        ArgumentNullException.ThrowIfNull(name);
        var key = (assembly.Name ?? "", @namespace ?? "", name, isValueType);
        return s_named.TryGetValue(key, out var shared)
            ? shared
            : s_named.GetOrAdd(key, static key => CreateNamed(
                new AssemblyIdentity(key.Assembly), key.Namespace, key.Name, key.IsValueType));
    }

    private static CliTypeIdentity CreateNamed(
        AssemblyIdentity assembly,
        string @namespace,
        string name,
        bool isValueType)
    {
        var fullName = string.IsNullOrEmpty(@namespace)
            ? name
            : $"{@namespace}.{name}";
        return fullName switch
        {
            "System.Void" => Primitive("void", CliValueKind.Void),
            "System.Boolean" => Primitive("bool", CliValueKind.I4),
            "System.Char" => Primitive("char", CliValueKind.I4),
            "System.SByte" => Primitive("i1", CliValueKind.I4),
            "System.Byte" => Primitive("u1", CliValueKind.I4),
            "System.Int16" => Primitive("i2", CliValueKind.I4),
            "System.UInt16" => Primitive("u2", CliValueKind.I4),
            "System.Int32" => Primitive("i4", CliValueKind.I4),
            "System.UInt32" => Primitive("u4", CliValueKind.I4),
            "System.Int64" => Primitive("i8", CliValueKind.I8),
            "System.UInt64" => Primitive("u8", CliValueKind.I8),
            "System.Single" => Primitive("f4", CliValueKind.F4),
            "System.Double" => Primitive("f8", CliValueKind.F8),
            "System.IntPtr" => Primitive("nativeint", CliValueKind.NativeInt),
            "System.UIntPtr" => Primitive("nativeuint", CliValueKind.NativeInt),
            "System.String" => Primitive(
                "string", CliValueKind.ManagedReference, isValueType: false),
            "System.Object" => Primitive(
                "object", CliValueKind.ManagedReference, isValueType: false),
            "System.RuntimeTypeHandle" => new(
                $"[{assembly.Name}]{fullName}",
                CliTypeShape.Named,
                CliValueKind.I4,
                isValueType,
                assembly: assembly,
                fullName: fullName),
            "System.RuntimeMethodHandle" or
            "System.RuntimeFieldHandle" => new(
                $"[{assembly.Name}]{fullName}",
                CliTypeShape.Named,
                CliValueKind.NativeInt,
                isValueType,
                assembly: assembly,
                fullName: fullName),
            // Vector128<T> and Vector<T> are 16 bytes that move as one Wasm v128
            // value; their instantiations take this kind from the definition.
            // So do Vector64<T> and System.Numerics' float vectors, as RyuJIT's
            // SIMD types: Vector4, Quaternion and Plane fill the 16 bytes,
            // Vector3 the low 12, and Vector64 and Vector2 the low 8, the lanes
            // above them undefined.
            // A program's or library's own type of one of these names is its own struct, whatever its fields.
            "System.Runtime.Intrinsics.Vector128`1" or
            "System.Runtime.Intrinsics.Vector64`1" or
            "System.Numerics.Vector`1" or
            "System.Numerics.Vector2" or
            "System.Numerics.Vector3" or
            "System.Numerics.Vector4" or
            "System.Numerics.Quaternion" or
            "System.Numerics.Plane" when assembly.Name == CoreLibrary.Name => new(
                $"[{assembly.Name}]{fullName}",
                CliTypeShape.Named,
                CliValueKind.V128,
                isValueType,
                assembly: assembly,
                fullName: fullName),
            _ => new(
                $"[{assembly.Name}]{fullName}",
                CliTypeShape.Named,
                isValueType
                    ? CliValueKind.ValueType
                    : CliValueKind.ManagedReference,
                isValueType,
                assembly: assembly,
                fullName: fullName),
        };
    }

    public static CliTypeIdentity Named(
        AssemblyIdentity assembly,
        string @namespace,
        string name,
        bool isValueType,
        CliValueKind stackKind)
    {
        var identity = Named(assembly, @namespace, name, isValueType);
        var defaultStackKind = isValueType
            ? CliValueKind.ValueType
            : CliValueKind.ManagedReference;

        if (identity.Shape != CliTypeShape.Named || identity.StackKind != defaultStackKind)
        {
            if (identity.StackKind != stackKind)
            {
                throw new ArgumentException(
                    "The requested stack kind conflicts with the canonical CLI type identity.",
                    nameof(stackKind));
            }

            return identity;
        }

        if ((!isValueType && stackKind != CliValueKind.ManagedReference)
            || (isValueType && stackKind is CliValueKind.Void
                or CliValueKind.ManagedReference
                or CliValueKind.ManagedAddress
                or CliValueKind.Unknown))
        {
            throw new ArgumentException(
                "The requested stack kind is incompatible with the named CLI type.",
                nameof(stackKind));
        }

        return identity.WithStackKind(stackKind);
    }

    public static CliTypeIdentity FromDefinition(TypeDefinitionModel type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var hasExplicitStorage = type.IsEnum || type.EnumUnderlyingType.StackKind != CliValueKind.ValueType;
        if (!hasExplicitStorage)
        {
            return Named(type.Key.Assembly, type.Namespace, type.Name, type.IsValueType);
        }

        var identity = Named(
            type.Key.Assembly,
            type.Namespace,
            type.Name,
            type.IsValueType,
            type.EnumUnderlyingType.StackKind);

        return identity.WithStackStorageType(type.EnumUnderlyingType);
    }

    public static CliTypeIdentity SzArray(CliTypeIdentity elementType)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        var derivation = new Derivation(DerivationKind.SzArray);
        return elementType.Derived(derivation) ?? elementType.Keep(derivation, new(
            $"{elementType.CanonicalName}[]",
            CliTypeShape.SzArray,
            CliValueKind.ManagedReference,
            isValueType: false,
            elementType));
    }

    public static CliTypeIdentity Array(CliTypeIdentity elementType, int rank)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        var derivation = new Derivation(DerivationKind.Array, rank);
        return elementType.Derived(derivation) ?? elementType.Keep(derivation, new(
            $"{elementType.CanonicalName}[{(rank == 1 ? "*" : new string(',', rank - 1))}]",
            CliTypeShape.Array,
            CliValueKind.ManagedReference,
            isValueType: false,
            elementType,
            arrayRank: rank));
    }

    public static CliTypeIdentity GenericInstantiation(
        CliTypeIdentity genericType,
        ImmutableArray<CliTypeIdentity> typeArguments)
    {
        ArgumentNullException.ThrowIfNull(genericType);
        typeArguments = typeArguments.IsDefault ? [] : typeArguments;
        var key = new TypeInstantiationKey(genericType, typeArguments);
        return s_instantiations.TryGetValue(key, out var shared)
            ? shared
            : s_instantiations.GetOrAdd(key, static key => new(
                $"{key.GenericType.CanonicalName}<{string.Join(',', key.TypeArguments.Select(type => type.CanonicalName))}>",
                CliTypeShape.GenericInstantiation,
                key.GenericType.StackKind,
                key.GenericType.IsValueType,
                elementType: key.GenericType,
                typeArguments: key.TypeArguments,
                stackStorageType: key.GenericType.StackStorageType));
    }

    public static CliTypeIdentity GenericParameter(bool method, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var first = method ? s_firstMethodParameter : s_firstTypeParameter;
        if (index == 0) return first;
        var derivation = new Derivation(DerivationKind.Parameter, index);
        return first.Derived(derivation) ?? first.Keep(derivation, CreateParameter(method, index));
    }

    private static CliTypeIdentity CreateParameter(bool method, int index) => new(
        $"{(method ? "!!" : "!")}{index}",
        method ? CliTypeShape.GenericMethodParameter : CliTypeShape.GenericTypeParameter,
        CliValueKind.Unknown,
        isValueType: false,
        genericParameterIndex: index);

    public static CliTypeIdentity ScopedGenericParameter(
        string ownerCanonicalName,
        bool method,
        int index)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerCanonicalName);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return new(
            $"generic-parameter:{ownerCanonicalName}:{(method ? "!!" : "!")}{index}",
            method ? CliTypeShape.GenericMethodParameter : CliTypeShape.GenericTypeParameter,
            CliValueKind.Unknown,
            isValueType: false,
            genericParameterIndex: index);
    }

    public static CliTypeIdentity ManagedByReference(CliTypeIdentity elementType)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        var derivation = new Derivation(DerivationKind.ManagedByReference);
        return elementType.Derived(derivation) ?? elementType.Keep(derivation, new(
            $"{elementType.CanonicalName}&",
            CliTypeShape.ManagedByReference,
            CliValueKind.ManagedAddress,
            isValueType: true,
            elementType));
    }

    public static CliTypeIdentity UnmanagedPointer(CliTypeIdentity elementType)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        var derivation = new Derivation(DerivationKind.UnmanagedPointer);
        return elementType.Derived(derivation) ?? elementType.Keep(derivation, new(
            $"{elementType.CanonicalName}*",
            CliTypeShape.UnmanagedPointer,
            CliValueKind.NativeInt,
            isValueType: true,
            elementType));
    }

    public static CliTypeIdentity FunctionPointer(CliFunctionPointerSignature signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(signature.Signature);
        ArgumentOutOfRangeException.ThrowIfNegative(signature.GenericArity);
        ArgumentOutOfRangeException.ThrowIfNegative(signature.RequiredParameterCount);
        if (signature.RequiredParameterCount > signature.Signature.ParameterSignatureTypes.Length)
            throw new ArgumentOutOfRangeException(nameof(signature));
        var key = new FunctionPointerKey(signature.Header, signature.GenericArity, signature.RequiredParameterCount,
            new(signature.Signature.ReturnSignatureType, signature.Signature.ParameterSignatureTypes));
        return s_functionPointers.TryGetValue(key, out var shared)
            ? shared
            : s_functionPointers.GetOrAdd(key, static (_, signature) => new(
                $"fnptr:{signature.Header:x2}:{signature.GenericArity}:{signature.RequiredParameterCount}:" +
                $"{signature.Signature.ReturnSignatureType.CanonicalName}" +
                $"({string.Join(',', signature.Signature.ParameterSignatureTypes.Select(type => type.CanonicalName))})",
                CliTypeShape.FunctionPointer,
                CliValueKind.NativeInt,
                isValueType: true,
                functionPointerSignature: signature), signature);
    }

    public static CliTypeIdentity Modified(
        CliTypeIdentity elementType,
        CliTypeIdentity modifier,
        bool isRequired)
    {
        ArgumentNullException.ThrowIfNull(elementType);
        ArgumentNullException.ThrowIfNull(modifier);
        var derivation = new Derivation(isRequired ? DerivationKind.RequiredModifier : DerivationKind.OptionalModifier, Other: modifier);
        return elementType.Derived(derivation) ?? elementType.Keep(derivation, new(
            $"{(isRequired ? "modreq" : "modopt")}({modifier.CanonicalName}){elementType.CanonicalName}",
            CliTypeShape.Modified,
            elementType.StackKind,
            elementType.IsValueType,
            elementType,
            customModifier: modifier,
            isRequiredModifier: isRequired));
    }

    public CliTypeIdentity WithStackKind(CliValueKind stackKind)
    {
        if (stackKind == StackKind) return this;
        var derivation = new Derivation(DerivationKind.StackKind, (int)stackKind);
        return Derived(derivation) ?? Keep(derivation, Variant(stackKind, StackStorageType));
    }

    public CliTypeIdentity WithStackStorageType(CliTypeIdentity storageType)
    {
        ArgumentNullException.ThrowIfNull(storageType);
        if (ReferenceEquals(storageType, StackStorageType) && storageType.StackKind == StackKind) return this;
        var derivation = new Derivation(DerivationKind.StackStorage, Other: storageType);
        return Derived(derivation) ?? Keep(derivation, Variant(storageType.StackKind, storageType));
    }

    private CliTypeIdentity Variant(CliValueKind stackKind, CliTypeIdentity? storageType) => new(
        CanonicalName,
        Shape,
        stackKind,
        IsValueType,
        ElementType,
        TypeArguments,
        GenericParameterIndex,
        ArrayRank,
        Assembly,
        FullName,
        storageType,
        FunctionPointerSignature,
        CustomModifier,
        IsRequiredModifier);

    // The identity this one keeps for a derivation, if it was made.
    private CliTypeIdentity? Derived(Derivation derivation)
    {
        for (var kept = Volatile.Read(ref _derived); kept is not null; kept = kept.Next)
        {
            if (kept.Derivation.Is(derivation)) return kept.Identity;
        }
        return null;
    }

    // Keeps the identity made for a derivation, unless another thread made it first: then that one is the identity.
    private CliTypeIdentity Keep(Derivation derivation, CliTypeIdentity made)
    {
        while (true)
        {
            var first = Volatile.Read(ref _derived);
            if (Derived(derivation) is { } kept) return kept;
            if (Interlocked.CompareExchange(ref _derived, new(derivation, made, first), first) == first) return made;
        }
    }

    private enum DerivationKind : byte
    {
        SzArray,
        Array,
        ManagedByReference,
        UnmanagedPointer,
        RequiredModifier,
        OptionalModifier,
        StackKind,
        StackStorage,
        Parameter,
    }

    // How an identity is made from another: a rank, stack kind or parameter index, or the other identity it takes. An equal
    // derivation gives the same object, so an instantiation of it is found by reference.
    private readonly record struct Derivation(DerivationKind Kind, int Number = 0, CliTypeIdentity? Other = null)
    {
        public bool Is(Derivation other) => Kind == other.Kind && Number == other.Number && ReferenceEquals(Other, other.Other);
    }

    private sealed record DerivedIdentity(Derivation Derivation, CliTypeIdentity Identity, DerivedIdentity? Next);

    public CliTypeIdentity Substitute(
        ImmutableArray<CliTypeIdentity> typeArguments,
        ImmutableArray<CliTypeIdentity> methodArguments = default)
    {
        typeArguments = typeArguments.IsDefault ? [] : typeArguments;
        methodArguments = methodArguments.IsDefault ? [] : methodArguments;
        return Shape switch
        {
            CliTypeShape.GenericTypeParameter when
                (uint)GenericParameterIndex < (uint)typeArguments.Length =>
                typeArguments[GenericParameterIndex],
            CliTypeShape.GenericMethodParameter when
                (uint)GenericParameterIndex < (uint)methodArguments.Length =>
                methodArguments[GenericParameterIndex],
            CliTypeShape.GenericTypeParameter or CliTypeShape.GenericMethodParameter =>
                this,
            CliTypeShape.SzArray => SzArray(
                ElementType!.Substitute(typeArguments, methodArguments)),
            CliTypeShape.Array => Array(
                ElementType!.Substitute(typeArguments, methodArguments), ArrayRank),
            CliTypeShape.ManagedByReference => ManagedByReference(
                ElementType!.Substitute(typeArguments, methodArguments)),
            CliTypeShape.UnmanagedPointer => UnmanagedPointer(
                ElementType!.Substitute(typeArguments, methodArguments)),
            CliTypeShape.Modified => Modified(
                ElementType!.Substitute(typeArguments, methodArguments),
                CustomModifier!, IsRequiredModifier),
            CliTypeShape.FunctionPointer => FunctionPointer(FunctionPointerSignature! with
            {
                Signature = FunctionPointerSignature.Signature.Substitute(typeArguments, methodArguments),
            }),
            CliTypeShape.GenericInstantiation => GenericInstantiation(
                ElementType!.Substitute(typeArguments, methodArguments),
                SubstituteArguments(TypeArguments, typeArguments, methodArguments)),
            _ => this,
        };
    }

    // The arguments substituted; the same array when none changes, so the instantiation
    // is found again without allocating.
    private static ImmutableArray<CliTypeIdentity> SubstituteArguments(
        ImmutableArray<CliTypeIdentity> arguments,
        ImmutableArray<CliTypeIdentity> typeArguments,
        ImmutableArray<CliTypeIdentity> methodArguments)
    {
        CliTypeIdentity[]? changed = null;
        for (var index = 0; index < arguments.Length; index++)
        {
            var substituted = arguments[index].Substitute(typeArguments, methodArguments);
            if (changed is null && ReferenceEquals(substituted, arguments[index])) continue;
            if (changed is null)
            {
                changed = new CliTypeIdentity[arguments.Length];
                for (var copied = 0; copied < index; copied++) changed[copied] = arguments[copied];
            }
            changed[index] = substituted;
        }
        return changed is null ? arguments : ImmutableCollectionsMarshal.AsImmutableArray(changed);
    }

    public bool Equals(CliTypeIdentity? other) =>
        ReferenceEquals(this, other) ||
        other is not null &&
        _hashCode == other._hashCode &&
        StringComparer.Ordinal.Equals(CanonicalName, other.CanonicalName);

    public override bool Equals(object? obj) => Equals(obj as CliTypeIdentity);

    // One type can have several identities, as an enum's with its storage and without, so == compares as Equals does.
    public static bool operator ==(CliTypeIdentity? left, CliTypeIdentity? right) => left is null ? right is null : left.Equals(right);

    public static bool operator !=(CliTypeIdentity? left, CliTypeIdentity? right) => !(left == right);

    public override int GetHashCode() => _hashCode;

    public override string ToString() => CanonicalName;

    // The number the numbering (non-zero) last gave this identity, if it was the last to number it.
    public bool TryGetNumber(int numbering, out int number)
    {
        var tagged = Volatile.Read(ref _number);
        number = (int)tagged;
        return numbering != 0 && (int)(tagged >> 32) == numbering;
    }

    // Keeps the number a numbering (non-zero) gave this identity. Equal identities that are not the same instance each
    // keep the number, which the numbering gives them alike; the number takes no part in equality.
    public void SetNumber(int numbering, int number) =>
        Volatile.Write(ref _number, ((long)numbering << 32) | (uint)number);
}

public sealed record CliFunctionPointerSignature(
    byte Header,
    int GenericArity,
    int RequiredParameterCount,
    MethodSignatureModel Signature);

public readonly record struct CliGenericContext(
    ImmutableArray<CliTypeIdentity> TypeArguments,
    ImmutableArray<CliTypeIdentity> MethodArguments)
{
    public static CliGenericContext Empty { get; } = new([], []);

    public CliGenericContext Normalize() => new(
        TypeArguments.IsDefault ? [] : TypeArguments,
        MethodArguments.IsDefault ? [] : MethodArguments);
}

public readonly record struct AssemblyIdentity(string Name)
{
    public override string ToString() => Name;
}

public readonly record struct EntityKey(AssemblyIdentity Assembly, int MetadataToken)
{
    public override string ToString() => $"{Assembly}:0x{MetadataToken:x8}";

    // Keys index the compiler's largest maps. The token separates entities within an
    // assembly; the assembly name's length and ends separate assemblies well enough without
    // hashing its text on every lookup (equality still compares it).
    public override int GetHashCode()
    {
        var name = Assembly.Name;
        return name is null || name.Length == 0
            ? MetadataToken
            : HashCode.Combine(MetadataToken, name.Length, name[0], name[^1]);
    }
}

public enum CliTypeLayoutKind
{
    Auto,
    Sequential,
    Explicit,
}

public enum CliGenericVariance
{
    Invariant,
    Covariant,
    Contravariant,
}

public sealed record TypeDefinitionModel(
    EntityKey Key,
    string Namespace,
    string Name,
    bool IsValueType,
    ImmutableArray<EntityKey> Fields,
    ImmutableArray<EntityKey> Methods)
{
    public CliTypeLayoutKind LayoutKind { get; init; }
    public int PackingSize { get; init; }
    public int DeclaredSize { get; init; }
    public int InlineArrayLength { get; init; }
    public int GenericArity { get; init; }
    public ImmutableArray<string> GenericParameterNames { get; init; } = [];
    public ImmutableArray<CliGenericVariance> GenericParameterVariances { get; init; } = [];
    // Each generic parameter's GenericParameterAttributes: variance and special constraints.
    public ImmutableArray<int> GenericParameterAttributes { get; init; } = [];
    // The definition's TypeAttributes, as Type.Attributes reports them.
    public int Attributes { get; init; }
    // A ref struct: the type carries IsByRefLikeAttribute.
    public bool IsByRefLike { get; init; }
    public bool IsInterface { get; init; }
    public bool IsAbstract { get; init; }
    public bool IsSealed { get; init; }
    public bool IsBeforeFieldInit { get; init; }
    public bool IsEnum { get; init; }
    public bool IsDelegate { get; init; }
    public CliTypeIdentity EnumUnderlyingType { get; init; } =
        CliTypeIdentity.FromStackKind(CliValueKind.ValueType);
    public ImmutableArray<EnumMemberModel> EnumMembers { get; init; } = [];
    public bool IsFlagsEnum { get; init; }

    // The enclosing type definition of a nested type.
    public EntityKey? DeclaringType { get; init; }

    private readonly Derived<(string, string), string> _fullName = new();
    private readonly Derived<ImmutableArray<EntityKey>, EntityKey?> _staticConstructor = new();

    // The type's initializer, its .cctor (ECMA-335 II.10.5.3), or null without one. Static calls and static field
    // accesses ask at every site, so the methods are scanned once per method list, not once per question.
    public EntityKey? FindStaticConstructor(IMethodRepository methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        return _staticConstructor.Get(Methods, (Methods: methods, Type: Key), static (keys, state) =>
        {
            EntityKey? found = null;
            foreach (var key in keys)
            {
                if (state.Methods.GetMethod(key).Name != ".cctor") continue;
                if (found is not null)
                {
                    throw new InvalidOperationException($"Type {state.Type} declares more than one type initializer.");
                }
                found = key;
            }
            return found;
        });
    }

    public string FullName => _fullName.Get(
        (Namespace, Name),
        static parts => string.IsNullOrEmpty(parts.Item1)
            ? parts.Item2
            : $"{parts.Item1}.{parts.Item2}");
}

public sealed record FieldDefinitionModel(
    EntityKey Key,
    EntityKey DeclaringType,
    string Name,
    CliValueKind FieldType,
    bool IsStatic)
{
    public ImmutableArray<byte> InitialData { get; init; } = [];
    public ulong? LiteralValue { get; init; }
    public int? ExplicitOffset { get; init; }
    public bool IsInitOnly { get; init; }
    public bool IsLiteral { get; init; }
    // The native type a [MarshalAs] gives the field, which runtime marshalling of a struct holding it honors; null
    // without one.
    public System.Runtime.InteropServices.UnmanagedType? MarshalAs { get; init; }
    // A [MarshalAs] that says more than a native type (a fixed array's or string's size, a custom marshaler), which a
    // marshalling stub does not take.
    public bool HasComplexMarshalAs { get; init; }
    // An inline [MarshalAs(ByValTStr or ByValArray)]: its SizeConst (characters or elements), and a ByValArray's
    // ArraySubType when it names one. MarshalAs is then ByValTStr or ByValArray, and HasComplexMarshalAs is set.
    public int? MarshalAsSizeConst { get; init; }
    public System.Runtime.InteropServices.UnmanagedType? MarshalAsArraySubType { get; init; }
    // A private field, which Marshal.OffsetOf on a derived class does not find.
    public bool IsPrivate { get; init; }
    // A public field, which Type.GetField finds with BindingFlags.Public rather than NonPublic.
    public bool IsPublic { get; init; }
    // An instance field an edit added to a class the running program already had. The class's objects have no room for it:
    // each one's value lives beside it (System.Runtime.CompilerServices.AddedFields), and no layout holds the field.
    public bool IsBesideObject { get; init; }

    // Which of its object's fields it is there.
    public string BesideObjectName => Key.ToString();
    public CliTypeIdentity SignatureType { get; init; } =
        CliTypeIdentity.FromStackKind(FieldType);

    public FieldDefinitionModel(
        EntityKey key,
        EntityKey declaringType,
        string name,
        CliTypeIdentity signatureType,
        bool isStatic)
        : this(key, declaringType, name, signatureType.StackKind, isStatic)
    {
        SignatureType = signatureType;
    }
}

public sealed record MethodSignatureModel
{
    // A signature known only by its stack kinds; its types are those kinds' identities.
    public MethodSignatureModel(
        CliValueKind ReturnType,
        ImmutableArray<CliValueKind> ParameterTypes)
    {
        this.ReturnType = ReturnType;
        this.ParameterTypes = ParameterTypes;
        ReturnSignatureType = CliTypeIdentity.FromStackKind(ReturnType);
        // An empty list is the shared empty array: record equality compares arrays by reference.
        var parameters = ParameterTypes.Length == 0 ? [] : new CliTypeIdentity[ParameterTypes.Length];
        for (var index = 0; index < parameters.Length; index++)
            parameters[index] = CliTypeIdentity.FromStackKind(ParameterTypes[index]);
        ParameterSignatureTypes = parameters.Length == 0 ? [] : ImmutableCollectionsMarshal.AsImmutableArray(parameters);
    }

    public MethodSignatureModel(
        CliTypeIdentity returnType,
        ImmutableArray<CliTypeIdentity> parameterTypes)
    {
        ArgumentNullException.ThrowIfNull(returnType);
        parameterTypes = parameterTypes.IsDefault ? [] : parameterTypes;
        ReturnType = returnType.StackKind;
        var kinds = parameterTypes.Length == 0 ? [] : new CliValueKind[parameterTypes.Length];
        for (var index = 0; index < kinds.Length; index++) kinds[index] = parameterTypes[index].StackKind;
        ParameterTypes = kinds.Length == 0 ? [] : ImmutableCollectionsMarshal.AsImmutableArray(kinds);
        ReturnSignatureType = returnType;
        ParameterSignatureTypes = parameterTypes;
    }

    public CliValueKind ReturnType { get; init; }
    public ImmutableArray<CliValueKind> ParameterTypes { get; init; }
    public CliTypeIdentity ReturnSignatureType { get; init; }
    public ImmutableArray<CliTypeIdentity> ParameterSignatureTypes { get; init; }

    // The arguments a call to a method with this signature takes from the stack, as its IL numbers them: the receiver
    // first when the call passes one (ECMA-335 II.15.4.1: an instance method's call; not its newobj, which makes the
    // receiver), then the parameters.
    public int ArgumentCount(bool hasReceiver) => ParameterTypes.Length + (hasReceiver ? 1 : 0);

    // What an instruction calling a method with this signature takes from the stack and leaves there (ECMA-335
    // III.3.19, III.4.21): a call or callvirt its arguments, pushing its result unless it returns void; a newobj its
    // parameters, pushing the object. Any other instruction calls no method.
    public (int Pops, int Pushes) CallStackEffect(CilOperation operation, bool isStatic) => operation switch
    {
        CilOperation.Call or CilOperation.CallVirtual => (ArgumentCount(!isStatic), Result),
        CilOperation.NewObject => (ArgumentCount(hasReceiver: false), 1),
        _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "The instruction calls no method."),
    };

    // What a calli through a function pointer of this signature takes and leaves (ECMA-335 III.3.20): its arguments,
    // then the pointer on top; its result unless it returns void.
    public (int Pops, int Pushes) IndirectCallStackEffect() => (ParameterTypes.Length + 1, Result);

    private int Result => ReturnType == CliValueKind.Void ? 0 : 1;

    // The signature with generic parameters replaced; this signature when none occurs.
    public MethodSignatureModel Substitute(
        ImmutableArray<CliTypeIdentity> typeArguments,
        ImmutableArray<CliTypeIdentity> methodArguments = default)
    {
        var returnType = ReturnSignatureType.Substitute(typeArguments, methodArguments);
        CliTypeIdentity[]? changed = null;
        for (var index = 0; index < ParameterSignatureTypes.Length; index++)
        {
            var parameter = ParameterSignatureTypes[index];
            var substituted = parameter.Substitute(typeArguments, methodArguments);
            if (changed is null && ReferenceEquals(substituted, parameter)) continue;
            if (changed is null)
            {
                changed = new CliTypeIdentity[ParameterSignatureTypes.Length];
                for (var copied = 0; copied < index; copied++) changed[copied] = ParameterSignatureTypes[copied];
            }
            changed[index] = substituted;
        }
        if (changed is null && ReferenceEquals(returnType, ReturnSignatureType))
            return this;
        return new(returnType, changed is null
            ? ParameterSignatureTypes
            : ImmutableCollectionsMarshal.AsImmutableArray(changed));
    }
}

public sealed record MethodDefinitionModel(
    EntityKey Key,
    EntityKey DeclaringType,
    string Name,
    bool IsStatic,
    MethodSignatureModel Signature,
    int RelativeVirtualAddress)
{
    public int GenericArity { get; init; }

    // The arguments its IL numbers and a call to it takes from the stack (MethodSignatureModel.ArgumentCount).
    public int ArgumentCount => Signature.ArgumentCount(!IsStatic);

    // The IL argument number of its first declared parameter: 1 where the receiver (this) is argument 0, else 0. An
    // argument number less this is the parameter's index.
    public int FirstParameterArgument => IsStatic ? 0 : 1;

    // What a call, callvirt or newobj naming it takes from the stack and leaves there (MethodSignatureModel).
    public (int Pops, int Pushes) CallStackEffect(CilOperation operation) => Signature.CallStackEffect(operation, IsStatic);

    public bool IsPublic { get; init; }
    public bool IsVirtual { get; init; }
    public bool IsNewSlot { get; init; }
    public bool IsFinal { get; init; }
    public bool IsAbstract { get; init; }
    // PreserveBaseOverridesAttribute: a covariant override that also replaces
    // every slot the method it overrides replaced (ECMA-335 II.10.3.4 as .NET 5
    // extends it).
    public bool PreservesBaseOverrides { get; init; }
    public bool IsAggressiveInlining { get; init; }
    public bool IsNoInlining { get; init; }
    // MethodImplOptions.Synchronized: the method holds its object's monitor (its type's, when static) while it runs.
    public bool IsSynchronized { get; init; }
    // StackTraceHiddenAttribute on the method or its declaring type.
    public bool IsStackTraceHidden { get; init; }
    // Private accessibility, which a member lookup on a derived type does not find.
    public bool IsPrivate { get; init; }
    // IntrinsicAttribute on a core library method. .NET's JIT expands the intrinsics it recognizes in place, so where
    // this compiler keeps the managed body, a small one is inlined as AggressiveInlining asks; a large body is a
    // software fallback, which the JIT calls.
    public bool IsIntrinsic { get; init; }
    public InteropImportDeclaration? JSImport { get; init; }
    // A [JSImport] of NetWasm's own where no JavaScript host runs the program, as in a WASI component: the method has
    // no JSImport and compiles to a body that throws PlatformNotSupportedException, as .NET's binding does without a
    // browser.
    public InteropImportDeclaration? UnboundJSImport { get; init; }
    public InteropExportDeclaration? JSExport { get; init; }
    // A JavaScript binding .NET's browser binding generator wrote for a library that NetWasm's interop does not take;
    // the method is ordinary code.
    public DeclinedJavaScriptBinding? DeclinedJavaScriptBinding { get; init; }
    // Set only where no JavaScript host runs the program: the method throws PlatformNotSupportedException there, as a
    // core library member marked [JavaScriptHostOnly], a library's generated JavaScript import (ordinary code there)
    // or NetWasm's own JavaScript import (a throwing body). Each one the program reaches gets warning NW1023, and none
    // is inlined, so the warnings are the same at every optimization level.
    public bool RequiresJavaScriptHost { get; init; }
    public WitImportDeclaration? WitImport { get; init; }
    public WitExportDeclaration? WitExport { get; init; }
    public WitPostReturnDeclaration? WitPostReturn { get; init; }
    public NativeImportDeclaration? NativeImport { get; init; }
    // A native import whose library the program does not link (NativeLibraryBinding): the method has no NativeImport
    // and compiles to a body that throws DllNotFoundException.
    public NativeImportDeclaration? UnboundNativeImport { get; init; }
    // A native import that takes runtime marshalling NetWasm provides: the method has no NativeImport and compiles to a
    // stub that marshals its arguments and calls the native method, which has.
    public NativeMarshallingStub? NativeMarshallingStub { get; init; }
    // A native import that takes or returns a value type by value: the method beside it the compiler provides, which
    // calls it with the managed convention's arguments and returns as a managed method does. A delegate or function
    // pointer bound to the import binds the forwarder, since the import's own function has the native ABI, which differs
    // where the managed convention passes a struct by its fields.
    public EntityKey? NativeImportForwarder { get; init; }
    // The native import this compiler-provided method forwards to (NativeImportForwarder).
    public EntityKey? ForwardsNativeImport { get; init; }
    // A delegate type's Invoke: the static method beside it, which the compiler provides, that a delegate over a native
    // function calls (Marshal.GetDelegateForFunctionPointer). It takes the object holding the pointer, then Invoke's
    // parameters.
    public EntityKey? NativeDelegateStub { get; init; }
    // A delegate type's Invoke: the callback native code calls a delegate of the type through, null when its signature needs a
    // conversion. The callback has the Invoke it calls instead, and the compiler provides its body.
    public EntityKey? NativeDelegateCallback { get; init; }
    public EntityKey? NativeDelegateCallbackOf { get; init; }
    public NativeCallbackDeclaration? NativeCallback { get; init; }
    // Whether the host calls the method, which no code of the program need do.
    public bool IsCalledByHost => JSExport is not null || WitExport is not null || WitPostReturn is not null || NativeCallback is not null;
    // Its assembly applies [DisableRuntimeMarshalling], so its P/Invokes, native callbacks and unmanaged calls follow
    // desktop .NET's disabled-marshalling rules.
    public bool DisablesRuntimeMarshalling { get; init; }
    public NativeMarshallingRules NativeMarshalling =>
        DisablesRuntimeMarshalling ? NativeMarshallingRules.Disabled : NativeMarshallingRules.Runtime;
    public UnsafeAccessors.UnsafeAccessorDeclaration? UnsafeAccessor { get; init; }
    public bool IsDelegateAsynchronousCall { get; init; }
    // MethodImplOptions.Async (0x2000): Roslyn's runtime async (runtime-async=on) compiled the method without a state
    // machine; its awaits are calls to AsyncHelpers that the runtime suspends in.
    public bool IsRuntimeAsync { get; init; }
    // A runtime-async method's resumption stub, which the compiler provides: the method (this key) takes more
    // parameters than a frame's resumer delegate does, so its frame resumes through the stub, which calls it with
    // placeholder arguments that its prologue replaces with the saved ones, as upstream's resumption stubs do.
    public EntityKey? RuntimeAsyncResumer { get; init; }
    // A runtime-async method whose lowered body runs in a method the compiler provides beside it (this key): the method
    // is then its entry, which takes the call mode and calls the body inside the catch that gives a Normal call its
    // faulted task and a resumed one its recorded fault, so the body itself is not wrapped in that catch.
    public EntityKey? RuntimeAsyncBody { get; init; }
    // The runtime-async method whose lowered body this compiler-provided method runs: it takes that method's parameters
    // and then the call mode its entry took.
    public EntityKey? RuntimeAsyncBodyOf { get; init; }
    // The MoveNext of the async state machine Roslyn compiled this method to (without runtime-async=on), when the
    // compiler rewrites that MoveNext into this method's runtime async body instead (IsRuntimeAsync is set too).
    public EntityKey? StateMachineMoveNext { get; init; }
    // An async iterator machine's MoveNextAsync compiled as runtime async (IsRuntimeAsync is set too): the machine's
    // MoveNext, whose body its own is rewritten from.
    public EntityKey? AsyncIteratorMoveNext { get; init; }
    // An async iterator machine's DisposeAsync compiled as runtime async (IsRuntimeAsync is set too): the machine's
    // MoveNextAsync, which it awaits with the machine in dispose mode.
    public EntityKey? AsyncIteratorDisposeOf { get; init; }
    // The method whose body this compiler-provided method runs unchanged (LoopTwins): the optimizer gave that method's
    // loops copies without null checks behind tests that run before anything the method does, and a failed test calls
    // this twin with the method's arguments.
    public EntityKey? LoopTwinOf { get; init; }
    // The feature switch a getter answers ([FeatureSwitchDefinition(name)] on its property), which a project's
    // Trim="true" RuntimeHostConfigurationOption folds to a constant at its call sites.
    public string? FeatureSwitch { get; init; }
    // The method's ILLink.Substitutions.xml stubs, which the project's folded feature switches select.
    public ImmutableArray<FeatureSwitchStub> FeatureSwitchStubs { get; init; } = [];

    public bool HasBody => RelativeVirtualAddress != 0;

    // Physical metadata readers still use HasBody. Managed analysis may also
    // consume compiler-generated accessor wrappers and the runtime-provided
    // delegate BeginInvoke/EndInvoke bodies, unbound native imports' and host-less JavaScript imports' throwing bodies
    // and native marshalling stubs, which have no physical RVA.
    public bool HasManagedBody =>
        HasBody || UnsafeAccessor is not null || IsDelegateAsynchronousCall || UnboundNativeImport is not null ||
        RequiresJavaScriptHost || UnboundJSImport is not null ||
        NativeMarshallingStub is not null || RuntimeAsyncResumer is not null || RuntimeAsyncBodyOf is not null ||
        ForwardsNativeImport is not null || LoopTwinOf is not null || NativeDelegateCallbackOf is not null;

    public ImmutableArray<CliValueKind> WasmParameterTypes => IsStatic
        ? Signature.ParameterTypes
        : Signature.ParameterTypes.Insert(0, CliValueKind.ManagedReference);
}

public sealed record PropertyDefinitionModel(
    EntityKey Key,
    EntityKey DeclaringType,
    string Name,
    CliTypeIdentity PropertyType,
    ImmutableArray<CliTypeIdentity> IndexParameterTypes,
    EntityKey? Getter,
    EntityKey? Setter);

public sealed record MethodInstanceModel(
    MethodDefinitionModel Definition,
    CliTypeIdentity DeclaringType,
    ImmutableArray<CliTypeIdentity> MethodArguments,
    MethodSignatureModel Signature)
{
    private readonly InstanceString _canonicalName = new();

    // A copy made with `with` keeps its own name rather than sharing the original's.
    private MethodInstanceModel(MethodInstanceModel original)
    {
        Definition = original.Definition;
        DeclaringType = original.DeclaringType;
        MethodArguments = original.MethodArguments;
        Signature = original.Signature;
        KnownArguments = original.KnownArguments;
        ReturnedArguments = original.ReturnedArguments;
        CreatesOnly = original.CreatesOnly;
        _canonicalName = new();
    }

    // A known-argument copy: the method compiled with these arguments fixed, which only the direct calls that pass them
    // reach. Its definition stays the method's, so its frames, attributes and metadata are the method's own.
    public KnownArgumentSet? KnownArguments { get; init; }

    // A returned-argument copy: the method compiled to take these arguments by value, where it takes them by reference, and to
    // return them after its own result. Its signature says so; its definition stays the method's.
    public ReturnedArgumentSet? ReturnedArguments { get; init; }

    // System.Object's constructor named as the class's own: a newobj of it creates an object of the class and runs none of the
    // class's constructors, whose code follows it in the method.
    public bool CreatesOnly { get; init; }

    // Whether it is a copy of its method, compiled for the callers that name the copy.
    public bool IsCopy => KnownArguments is not null || ReturnedArguments is not null;

    // The method a copy was made from, or this instance when it is no copy. What shows the method rather
    // than compiles it (a stack frame's name and source locations) reads this, so a copy's frames are its method's. A
    // method, not a property, since a record prints its properties and this one returns the instance itself.
    public MethodInstanceModel WithoutKnownArguments() => KnownArguments is null && ReturnedArguments is null ? this : this with
    {
        KnownArguments = null,
        ReturnedArguments = null,
        Signature = ReturnedArguments?.Signature ?? Signature,
    };

    // The compiler keys its tables by this name, so it is built once per instance.
    public string CanonicalName => _canonicalName.Get(
        this,
        static method => $"{method.DeclaringType.CanonicalName}::0x{method.Definition.Key.MetadataToken:x8}" +
            (method.MethodArguments.IsEmpty
                ? ""
                : $"<{string.Join(',', method.MethodArguments.Select(type => type.CanonicalName))}>") +
            method.KnownArguments?.CanonicalText + method.ReturnedArguments?.CanonicalText + (method.CreatesOnly ? "[created]" : ""));

    public bool IsConstructed =>
        DeclaringType.Shape is CliTypeShape.GenericInstantiation or CliTypeShape.Array ||
        !MethodArguments.IsEmpty || IsCopy || CreatesOnly;

    // The arguments its IL numbers and a call to it takes from the stack (MethodSignatureModel.ArgumentCount). An
    // instance's signature has its definition's parameters, instantiated.
    public int ArgumentCount => Signature.ArgumentCount(!Definition.IsStatic);

    // The types its IL's arguments have: an instance method's receiver first, a value type's by reference. A method, not a
    // property, since a record prints its properties.
    public ImmutableArray<CliTypeIdentity> GetArgumentTypes() => Definition.IsStatic
        ? Signature.ParameterSignatureTypes
        : Signature.ParameterSignatureTypes.Insert(
            0, DeclaringType.IsValueType ? CliTypeIdentity.ManagedByReference(DeclaringType) : DeclaringType);

    // The IL argument number of its first declared parameter (MethodDefinitionModel.FirstParameterArgument).
    public int FirstParameterArgument => Definition.FirstParameterArgument;

    // What a call, callvirt or newobj naming it takes from the stack and leaves there (MethodSignatureModel).
    public (int Pops, int Pushes) CallStackEffect(CilOperation operation) =>
        Signature.CallStackEffect(operation, Definition.IsStatic);

    public bool HasEquivalentDescriptorFacts(MethodInstanceModel? other)
    {
        if (other is null)
        {
            return false;
        }

        return Definition.Key == other.Definition.Key &
            Definition.DeclaringType == other.Definition.DeclaringType &
            StringComparer.Ordinal.Equals(Definition.Name, other.Definition.Name) &
            Definition.IsStatic == other.Definition.IsStatic &
            Definition.GenericArity == other.Definition.GenericArity &
            Definition.IsPublic == other.Definition.IsPublic &
            Definition.IsVirtual == other.Definition.IsVirtual &
            Definition.IsNewSlot == other.Definition.IsNewSlot &
            Definition.IsFinal == other.Definition.IsFinal &
            Definition.IsAbstract == other.Definition.IsAbstract &
            Definition.IsAggressiveInlining == other.Definition.IsAggressiveInlining &
            Definition.IsNoInlining == other.Definition.IsNoInlining &
            Definition.IsSynchronized == other.Definition.IsSynchronized &
            Definition.IsStackTraceHidden == other.Definition.IsStackTraceHidden &
            Definition.IsPrivate == other.Definition.IsPrivate &
            Definition.IsIntrinsic == other.Definition.IsIntrinsic &
            Definition.UnsafeAccessor == other.Definition.UnsafeAccessor &
            Definition.NativeImport == other.Definition.NativeImport &
            Definition.UnboundNativeImport == other.Definition.UnboundNativeImport &
            // An unbound JavaScript import's body is the same throw whatever it imports.
            (Definition.UnboundJSImport is null) == (other.Definition.UnboundJSImport is null) &
            Definition.NativeMarshallingStub == other.Definition.NativeMarshallingStub &
            Definition.NativeImportForwarder == other.Definition.NativeImportForwarder &
            Definition.NativeDelegateStub == other.Definition.NativeDelegateStub &
            Definition.NativeDelegateCallback == other.Definition.NativeDelegateCallback &
            Definition.NativeDelegateCallbackOf == other.Definition.NativeDelegateCallbackOf &
            Definition.ForwardsNativeImport == other.Definition.ForwardsNativeImport &
            Definition.RuntimeAsyncResumer == other.Definition.RuntimeAsyncResumer &
            Definition.RuntimeAsyncBody == other.Definition.RuntimeAsyncBody &
            Definition.RuntimeAsyncBodyOf == other.Definition.RuntimeAsyncBodyOf &
            Definition.LoopTwinOf == other.Definition.LoopTwinOf &
            StringComparer.Ordinal.Equals(Definition.FeatureSwitch, other.Definition.FeatureSwitch) &
            Definition.FeatureSwitchStubs.SequenceEqual(other.Definition.FeatureSwitchStubs) &
            (Definition.NativeCallback is null
                ? other.Definition.NativeCallback is null
                : Definition.NativeCallback.HasEquivalentFacts(
                    other.Definition.NativeCallback)) &
            HasEquivalentSignature(Definition.Signature, other.Definition.Signature) &
            DeclaringType.Equals(other.DeclaringType) &
            MethodArguments.AsSpan().SequenceEqual(other.MethodArguments.AsSpan()) &
            Equals(KnownArguments, other.KnownArguments) &
            Equals(ReturnedArguments, other.ReturnedArguments) &
            CreatesOnly == other.CreatesOnly &
            HasEquivalentSignature(Signature, other.Signature);
    }

    private static bool HasEquivalentSignature(
        MethodSignatureModel left,
        MethodSignatureModel right) =>
        left.ReturnSignatureType.Equals(right.ReturnSignatureType) &
        left.ParameterSignatureTypes.AsSpan().SequenceEqual(
            right.ParameterSignatureTypes.AsSpan());
}

public sealed record FieldInstanceModel(
    FieldDefinitionModel Definition,
    CliTypeIdentity DeclaringType,
    CliTypeIdentity FieldType)
{
    private readonly InstanceString _canonicalName = new();

    private FieldInstanceModel(FieldInstanceModel original)
    {
        Definition = original.Definition;
        DeclaringType = original.DeclaringType;
        FieldType = original.FieldType;
        _canonicalName = new();
    }

    public string CanonicalName => _canonicalName.Get(
        this,
        static member => $"{member.DeclaringType.CanonicalName}::0x{member.Definition.Key.MetadataToken:x8}");

    public bool IsConstructed =>
        DeclaringType.Shape == CliTypeShape.GenericInstantiation;
}

public sealed record PropertyInstanceModel(
    PropertyDefinitionModel Definition,
    CliTypeIdentity DeclaringType,
    CliTypeIdentity PropertyType,
    ImmutableArray<CliTypeIdentity> IndexParameterTypes,
    MethodInstanceModel? Getter,
    MethodInstanceModel? Setter)
{
    private readonly InstanceString _canonicalName = new();

    private PropertyInstanceModel(PropertyInstanceModel original)
    {
        Definition = original.Definition;
        DeclaringType = original.DeclaringType;
        PropertyType = original.PropertyType;
        IndexParameterTypes = original.IndexParameterTypes;
        Getter = original.Getter;
        Setter = original.Setter;
        _canonicalName = new();
    }

    public string CanonicalName => _canonicalName.Get(
        this,
        static member => $"{member.DeclaringType.CanonicalName}::0x{member.Definition.Key.MetadataToken:x8}");

    public bool IsConstructed =>
        DeclaringType.Shape == CliTypeShape.GenericInstantiation;

    public bool HasEquivalentDescriptorFacts(PropertyInstanceModel? other)
    {
        if (other is null)
        {
            return false;
        }

        return Definition.Key == other.Definition.Key &
            Definition.DeclaringType == other.Definition.DeclaringType &
            StringComparer.Ordinal.Equals(Definition.Name, other.Definition.Name) &
            Definition.PropertyType.Equals(other.Definition.PropertyType) &
            Definition.IndexParameterTypes.AsSpan().SequenceEqual(
                other.Definition.IndexParameterTypes.AsSpan()) &
            Definition.Getter == other.Definition.Getter &
            Definition.Setter == other.Definition.Setter &
            DeclaringType.Equals(other.DeclaringType) &
            PropertyType.Equals(other.PropertyType) &
            IndexParameterTypes.AsSpan().SequenceEqual(
                other.IndexParameterTypes.AsSpan()) &
            HasEquivalentAccessorFacts(Getter, other.Getter) &
            HasEquivalentAccessorFacts(Setter, other.Setter);
    }

    private static bool HasEquivalentAccessorFacts(
        MethodInstanceModel? left,
        MethodInstanceModel? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return left.HasEquivalentDescriptorFacts(right);
    }
}

public sealed record MethodImplementationInstanceModel(
    MethodInstanceModel Body,
    MethodInstanceModel Declaration);

public sealed record DispatchTargetModel(
    CliTypeIdentity ReceiverType,
    MethodInstanceModel Method);

// A virtual or interface call with at least this many targets calls one generated dispatch function per declaration
// (SharedVirtualDispatch) instead of carrying its own. Calls on object's Equals, GetHashCode and ToString use CoreLib's
// shared bodies instead, at the threshold the preset's ObjectDispatchPolicy sets.
public static class SharedDispatchPolicy
{
    public const int MinimumTargets = 32;
}

public sealed record DispatchCallSiteModel(
    string Caller,
    int IlOffset,
    MethodInstanceModel Declaration,
    ImmutableArray<DispatchTargetModel> Targets)
{
    public string Key => $"{Caller}@{IlOffset:x8}";

    // The call uses the shared body for its declaration (SharedDispatchPolicy): it is an unbounded virtual call
    // on object, so its targets are every allocated type, as the shared body's own call's are.
    public bool SharesObjectDispatch { get; init; }

    // The targets are only the receivers the receiver flow found reach the call (no bound admitted others): a
    // receiver outside them is an analysis gap and throws, so no unchecked fallback serves it.
    public bool PreciseTargets { get; init; }

    // The receiver flow found every receiver that reaches the call (PreciseTargets), and each runs the same method: the
    // call runs that method directly, its receiver checked for null only (an audit build checks its type too).
    public bool RunsOneMethod
    {
        get
        {
            if (!PreciseTargets || Targets.IsDefaultOrEmpty) return false;
            var method = Targets[0].Method.CanonicalName;
            foreach (var target in Targets)
            {
                if (!string.Equals(target.Method.CanonicalName, method, StringComparison.Ordinal)) return false;
            }
            return true;
        }
    }

    // The targets are those of the receivers the receiver flow admitted, some through a bound (a value it could not
    // follow, bounded by a declared type): dispatch serves a receiver outside them with its last case, unchecked.
    public bool BoundedTargets { get; init; }

    // No type the program makes implements the call's slot use, whatever the receiver flow admitted: only a null
    // receiver can reach the call. Targets the flow narrowed to none do not make a slot unimplemented.
    public bool SlotUnimplemented { get; init; }

    // A patch may give the running program receivers of types it does not have now (ProgramTypesPolicy.Open), so the
    // targets are not all the call will ever need.
    public bool OpenReceivers { get; init; }

    // Qualification (the receiver flow audit): the receiver types the receiver flow analysis found reach the call. A
    // receiver of any other type fails with AuditMessage through AuditFailure; dispatch itself is unchanged.
    // Default when the call is not audited.
    public ImmutableArray<CliTypeIdentity> AuditedReceivers { get; init; }

    public string? AuditMessage { get; init; }

    public MethodInstanceModel? AuditFailure { get; init; }
}

public sealed record TypeTestSiteModel(
    string Caller,
    int IlOffset,
    CliTypeIdentity TargetType,
    ImmutableArray<CliTypeIdentity> MatchingTypes)
{
    public string Key => $"{Caller}@{IlOffset:x8}";
}

public interface ITypeRepository
{
    TypeDefinitionModel GetTypeDefinition(EntityKey key);
}

public interface IFieldRepository
{
    FieldDefinitionModel GetField(EntityKey key);
}

public interface IMethodRepository
{
    MethodDefinitionModel GetMethod(EntityKey key);
}

public interface ISymbolFormatter
{
    string Format(EntityKey key);
    string Format(MethodDefinitionModel method);
}

public interface ITypeClassifier
{
    bool IsDelegateType(EntityKey type);
}

public enum RuntimeIntrinsic
{
    StringLength,
    ArrayNativeLength,
    ArrayRank,
    ArrayGetLength,
    ArrayGetLowerBound,
    ArrayGetValue,
    ArrayCopy,
    ArrayClear,
    ArrayClone,
    ArrayCloneRange,
    StringCharacterAt,
    StringGetRawDataReference,
    StringEqualsOrdinal,
    StringAllocate,
    GcCollect,
    WeakHandleCreate,
    WeakHandleGet,
    WeakHandleSet,
    WeakHandleRelease,
    GcHandleCreate,
    GcHandleGet,
    GcHandleAddress,
    GcHandleSet,
    GcHandleRelease,
    GcGetMetric,
    GcMetricIsSupported,
    GcWaitForPendingFinalizers,
    ObjectIdentityHash,
    BoxedValueClone,
    DelegateClone,
    RuntimeHelpersEquals,
    RandomSeed,
    ValueTypeEquals,
    ValueTypeGetHashCode,
    SuppressFinalize,
    ReRegisterForFinalize,
    ReportUnobservedTaskException,
    ExceptionDispatchPreserved,
    JSObjectDispose,
    JSSubscriptionDispose,
    IsReferenceOrContainsReferences,
    UnsafeAdd,
    UnsafeAs,
    UnsafeAsRef,
    UnsafeAsRefManaged,
    UnsafeNullRef,
    UnsafeIsAddressGreaterThan,
    UnsafeSizeOf,
    UnsafeByteOffset,
    UnsafeAddByteOffset,
    UnsafeObjectAs,
    UnsafeUnbox,
    NativeMemoryAlloc,
    NativeMemoryRealloc,
    NativeMemoryFree,
    NativeMemoryAlignedAlloc,
    NativeMemoryAlignedRealloc,
    NativeMemoryAlignedFree,
    NativeMemoryClear,
    NativeMemoryCopy,
    NativeMemoryFill,
    ArrayLoopFill,
    ArrayLoopCopy,
    ArrayLoopFillInBounds,
    ArrayLoopCopyInBounds,
    ArrayLoopXor,
    ArrayLoopOr,
    ArrayLoopAnd,
    GetArrayDataReference,
    NullableGetUnderlyingType,
    EnumEquals,
    EnumGetHashCode,
    EnumCompareTo,
    EnumGetTypeCode,
    EnumHasFlag,
    EnumGetNames,
    EnumGetName,
    EnumGetValues,
    EnumIsDefined,
    EnumGetMetadata,
    EnumGetUnderlyingType,
    EnumToString,
    EnumFormat,
    EnumToObject,
    EnumConvert,
    NativeIntegerSize,
    SingleToInt32Bits,
    Int32BitsToSingle,
    DoubleToInt64Bits,
    Int64BitsToDouble,
    FloatingAbsolute,
    FloatingCeiling,
    FloatingFloor,
    FloatingTruncate,
    FloatingRound,
    FloatingSquareRoot,
    IntegerLeadingZeroCount,
    IntegerLog2,
    IntegerPopulationCount,
    IntegerTrailingZeroCount,
    IntegerRotateLeft,
    IntegerRotateRight,
    IntegerDivRem,
    ComponentReallocate,
    ComponentFree,
    ComponentResourceHandleCreate,
    ComponentResourceHandleGet,
    ComponentResourceHandleRelease,
    ObjectArrayDelegateAdapterCreate,
    MemberExecuteMethod,
    DelegateDynamicInvoke,
    MemberReadField,
    MemberWriteField,
    EphemeronHandleCreate,
    EphemeronHandleGetKey,
    EphemeronHandleGetValue,
    EphemeronHandleSetTargetToNull,
    EphemeronHandleSetValue,
    EphemeronHandleRelease,
    FloatingCopySign,
    ObjectClone,
    ArrayElementType,
    ArrayPrimitiveElementType,
    ArraySetValue,
    AllocateUninitializedArray,
    ArrayCreateInstance,
    JavaScriptHost,
    // RuntimeHelpers.IsKnownConstant: true for an argument constant folding knows, false otherwise.
    IsKnownConstant,
    ArrayCreateRectangularInstance,
    RunClassConstructor,
    AllocateUninitializedObject,
    StructMarshallingData,
    StructMarshallingFieldNames,
    FloatingMaximum,
    FloatingMinimum,
    SimdAdd,
    SimdSubtract,
    SimdMultiply,
    SimdBitwiseAnd,
    SimdBitwiseOr,
    SimdExclusiveOr,
    SimdAndNot,
    SimdOnesComplement,
    SimdNegate,
    SimdAbsolute,
    SimdMinimum,
    SimdMaximum,
    // MinNative and MaxNative: NaN and signed zeros follow the hardware.
    SimdMinimumNative,
    SimdMaximumNative,
    SimdEquals,
    SimdGreaterThan,
    SimdGreaterThanOrEqual,
    SimdLessThan,
    SimdLessThanOrEqual,
    SimdConditionalSelect,
    SimdShuffle,
    SimdShiftLeft,
    SimdShiftRightArithmetic,
    SimdShiftRightLogical,
    SimdEqualsAll,
    SimdNotEqualsAll,
    SimdEqualsAny,
    SimdExtractMostSignificantBits,
    SimdCreateBroadcast,
    SimdCreateElements,
    SimdLoad,
    SimdStore,
    SimdToScalar,
    SimdGetElement,
    SimdWithElement,
    SimdSum,
    SimdDivide,
    SimdSquareRoot,
    SimdFloor,
    SimdCeiling,
    SimdTruncate,
    SimdRound,
    SimdConvert,
    SimdWidenLower,
    SimdWidenUpper,
    SimdNarrow,
    // NarrowWithSaturation between integer lanes.
    SimdNarrowSaturate,
    SimdAddSaturate,
    SimdSubtractSaturate,
    SimdMultiplyAddEstimate,
    SimdCompareAll,
    SimdCompareAny,
    SimdPermute,
    SimdReverse,
    SimdIndices,
    SimdCreateScalar,
    // A Vector128's Vector64 halves: GetLower and GetUpper, WithLower and WithUpper, Create from two halves, and
    // Vector64's ToVector128 and ToVector128Unsafe.
    SimdGetHalf,
    SimdWithHalf,
    SimdCreateFromHalves,
    SimdHalfToVector,
    SimdReinterpret,
    PackedSimdIsSupported,
    PackedSimdInstruction,
    // One RelaxedSimd overload, in a build with relaxed SIMD.
    RelaxedSimdInstruction,
    NumericsToVector128,
    NumericsFromVector128,
    ObjectContainsReferences,
    TypeBaseId,
    TypeIsAssignable,
    PreallocatedOutOfMemoryException,
    StackTraceRegisterSymbol,
    // The write barrier over a range of memory that received references (Buffer.RecordReferenceWrites).
    RecordReferenceWrites,
    // The collector's generation of an object (GC.GetGeneration).
    GcObjectGeneration,
    // A collection of the youngest generation (GC.Collect(0) under a collector with generations).
    GcCollectYoung,
    // An event loop's idle and quiet collections (GCCollectionRuntime.CollectWhenIdle and CollectWhenQuiet).
    GcCollectWhenIdle,
    GcCollectWhenQuiet,
    // Runs the parameterless constructor of a structure PtrToStructure creates by its runtime type
    // (StructureMarshallingRuntime.Construct).
    StructMarshallingConstruct,
    // Runs the finalizers a collection has queued and yields the exception one let escape, or null
    // (GCFinalizerRuntime.RunQueued; the runtime's finalizer safepoint).
    GcRunQueuedFinalizers,
    // Array.CreateInstance with lower bounds (Array.InternalCreateBoundedInstance): ArrayCreateRectangularInstance's
    // contract, and the only creation of a rank-one array with lower bounds (T[*]).
    ArrayCreateBoundedInstance,
    // NonZeroAddress.Of: its argument, which the compiler has shown is not 0, so an access through it is not checked.
    NonZeroAddress,
    // InBoundsIndex.Of: its index, which the compiler has shown lies within its array's bounds, so an access of that
    // array at it is not checked.
    InBoundsIndex,
    // Array.InternalCreateSharedInstance: the shared array of a rank and boundedness with an element in its header
    // (SharedArrayShapes), ArrayCreateRectangularInstance's arguments; null without a shared array of that shape.
    ArrayCreateSharedInstance,
    // DispatchMissRuntime.Report: the runtime's report of a call that met a target the analysis ruled out
    // (RuntimeExceptionHelpers.ReportDispatchMiss), before managed.throw traps.
    ReportDispatchMiss,
    // StructureMarshallingRuntime.ObjectStart: a managed reference to the object's first byte, for structure
    // marshalling's walk over a payload at the offsets its descriptor gives.
    StructMarshallingObjectStart,
    // String.LiteralsStart and LiteralsEnd: the addresses of the first static string and of the end of the last, which
    // lie one after another (StringDataBuilder), for the table of interned strings.
    StringLiteralsStart,
    StringLiteralsEnd,
    // Ends the program at once: Wasm's unreachable.
    Trap,
}

public static class RuntimeIntrinsicKinds
{
    // The portable Vector128<T> and Vector<T> operations lowered to Wasm SIMD.
    public static bool IsSimdVector(RuntimeIntrinsic intrinsic) =>
        intrinsic is >= RuntimeIntrinsic.SimdAdd and <= RuntimeIntrinsic.SimdReinterpret;

    // ValueType's Equals and GetHashCode compare and hash the boxed value's own fields, so what
    // they do depends on the receiver's exact type, not on the method that names them.
    public static bool DependsOnReceiverType(RuntimeIntrinsic intrinsic) =>
        intrinsic is RuntimeIntrinsic.ValueTypeEquals or RuntimeIntrinsic.ValueTypeGetHashCode;
}

public interface IRuntimeIntrinsicRegistry
{
    bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic);
}
