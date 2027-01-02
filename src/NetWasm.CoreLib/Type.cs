// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace System
{
    // NetWasm: every Type object is a RuntimeType, as on .NET, so a type is its own TypeInfo. The runtime makes them,
    // except a shared array's (SharedArrayType), which CoreLib makes.
    internal class RuntimeType : TypeInfo
    {
        private RuntimeType() { }

        private protected RuntimeType(int semanticTypeId) : base(semanticTypeId) { }

        // Mono's signature. The compiler replaces each call whose types are constants and whose arguments meet the
        // generic type's constraints with a construction of the closed type (GenericInstanceCreationRewriter); without
        // a type made at run time, any other call has nothing to construct.
        [Intrinsic]
        internal static object CreateInstanceForAnotherGenericParameter(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type genericType,
            RuntimeType genericArgument,
            RuntimeType? genericArgument2 = null) =>
            throw new PlatformNotSupportedException(
                $"Constructing {genericType} over a type known only at run time is not supported on NetWasm.");
    }

    public abstract partial class Type : MemberInfo
    {
        public static readonly Type[] EmptyTypes = Array.Empty<Type>();

        internal int SemanticTypeId = 0;

        // Canonical runtime Type objects are created directly by get_type_object.
        // User-defined metadata providers need a separate supported construction model.
        protected Type()
        {
            throw new PlatformNotSupportedException("Constructing custom Type metadata providers is not supported on NetWasm.");
        }

        // A shared array's type (SharedArrayType), which CoreLib makes for an array type the program has none of.
        private protected Type(int semanticTypeId) => SemanticTypeId = semanticTypeId;

        // The compiler lowers every call, this one included, to the handle's type; the body is
        // what a delegate or function pointer to the method runs.
        [Intrinsic]
        public static Type? GetTypeFromHandle(RuntimeTypeHandle handle) => GetTypeFromHandle(handle);

        // RuntimeTypeHandle uses the compiler's 32-bit semantic type identity on
        // both Wasm targets, matching ldtoken and GetTypeFromHandle.
        public RuntimeTypeHandle TypeHandle
        {
            [Intrinsic]
            get => Unsafe.As<int, RuntimeTypeHandle>(ref SemanticTypeId);
        }


        public static RuntimeTypeHandle GetTypeHandle(object o)
        {
            ArgumentNullException.ThrowIfNull(o);
            return o.GetType().TypeHandle;
        }

        // Lowered like GetTypeFromHandle.
        internal static Type GetTypeFromSemanticId(int semanticTypeId) => GetTypeFromSemanticId(semanticTypeId);
        public bool IsValueType
        {
            [Intrinsic]
            get => IsValueTypeImpl();
        }
        public bool IsEnum
        {
            [Intrinsic]
            get => HasFlag(RuntimeTypeFactsFlags.Enum);
        }
        public bool IsInterface => HasFlag(RuntimeTypeFactsFlags.Interface);
        public bool IsByRef => IsByRefImpl();
        public bool IsPointer => IsPointerImpl();
        public bool ContainsGenericParameters =>
            HasFlag(RuntimeTypeFactsFlags.ContainsGenericParameters);
        public bool IsGenericTypeDefinition =>
            HasFlag(RuntimeTypeFactsFlags.GenericTypeDefinition);
        public bool IsGenericType
        {
            [Intrinsic]
            get => HasFlag(RuntimeTypeFactsFlags.GenericType);
        }
        public bool IsArray => IsArrayImpl();
        public bool IsSZArray => HasFlag(RuntimeTypeFactsFlags.SzArray);
        public bool IsClass => HasFlag(RuntimeTypeFactsFlags.Class);
        public bool IsSealed => HasFlag(RuntimeTypeFactsFlags.Sealed);
        public bool IsAbstract => HasFlag(RuntimeTypeFactsFlags.Abstract);

        public Type[] GetGenericArguments()
        {
            int[]? typeIds = RuntimeTypeTable.GenericArguments(SemanticTypeId);
            if (typeIds is null)
            {
                return [];
            }

            var arguments = new Type[typeIds.Length];
            for (int index = 0; index < arguments.Length; index++)
            {
                arguments[index] = GetTypeFromSemanticId(typeIds[index]);
            }
            return arguments;
        }

        internal bool IsNullable => HasFlag(RuntimeTypeFactsFlags.Nullable);

        public Type? BaseType
        {
            get
            {
                int typeId = InternalGetBaseTypeId(SemanticTypeId);
                return typeId == 0 ? null : GetTypeFromSemanticId(typeId);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TypeCode GetTypeCode(Type? type) =>
            type is null ? TypeCode.Empty : type.GetTypeCodeImpl();

        [Intrinsic]
        public bool IsAssignableTo([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] Type? targetType) =>
            targetType?.IsAssignableFrom(this) ?? false;

        [Intrinsic]
        public bool IsAssignableFrom([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] Type? c)
        {
            if (c is null)
            {
                return false;
            }
            if (this == typeof(object) && c.IsInterface)
            {
                return true;
            }
            // Type.IsAssignableFrom's documented case beyond casting: a Nullable<T> from its T.
            if (IsNullable && c.SemanticTypeId == RuntimeTypeTable.NullableUnderlying(SemanticTypeId))
            {
                return true;
            }
            if (c is SharedArrayType || this is SharedArrayType)
            {
                return SharedArrays.IsAssignable(this, c);
            }
            // The runtime walks c's base chain and its casting lists, as a cast does.
            return InternalIsTypeAssignable(c.SemanticTypeId, SemanticTypeId) != 0;
        }

        public bool IsSubclassOf(Type? c)
        {
            // .NET's runtime type names it so.
            ArgumentNullException.ThrowIfNull(c, "type");
            if (this == c)
            {
                return false;
            }
            for (Type? current = BaseType; current is not null; current = current.BaseType)
            {
                if (current == c)
                {
                    return true;
                }
            }
            return c == typeof(object);
        }

        public bool IsEquivalentTo(Type? other) => this == other;

        public bool IsInstanceOfType(object? o) =>
            o is not null && IsAssignableFrom(o.GetType());

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) =>
            Runtime.CompilerServices.RuntimeCustomAttributes.GetMany(
                this,
                attributeType,
                inherit);

        public override bool IsDefined(Type attributeType, bool inherit) =>
            Runtime.CompilerServices.RuntimeCustomAttributes.IsDefined(
                this,
                attributeType,
                inherit);

        [Intrinsic]
        public static bool operator ==(Type? left, Type? right) =>
            object.ReferenceEquals(left, right);
        [Intrinsic]
        public static bool operator !=(Type? left, Type? right) =>
            !object.ReferenceEquals(left, right);
        public override bool Equals(object? o) =>
            o is Type other && this == other;
        public override int GetHashCode() => SemanticTypeId;

        private bool HasFlag(int flag) => (RuntimeTypeTable.Flags(SemanticTypeId) & flag) != 0;

        // The runtime type table's address.
        [MethodImpl(MethodImplOptions.InternalCall)]
        internal static extern nint InternalGetFacts();

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern int InternalGetBaseTypeId(int semanticTypeId);

        [MethodImpl(MethodImplOptions.InternalCall)]
        internal static extern int InternalIsTypeAssignable(int candidateTypeId, int targetTypeId);
    }

    internal static class RuntimeTypeFactsFlags
    {
        internal const int ValueType = 1 << 0;
        internal const int Enum = 1 << 1;
        internal const int Interface = 1 << 2;
        internal const int ByReference = 1 << 3;
        internal const int Pointer = 1 << 4;
        internal const int ContainsGenericParameters = 1 << 5;
        internal const int GenericTypeDefinition = 1 << 6;
        internal const int GenericType = 1 << 7;
        internal const int Array = 1 << 8;
        internal const int SzArray = 1 << 9;
        internal const int Class = 1 << 10;
        internal const int Sealed = 1 << 11;
        internal const int Nullable = 1 << 12;
        internal const int Abstract = 1 << 13;
        internal const int GenericTypeParameter = 1 << 14;
        internal const int GenericMethodParameter = 1 << 15;
        internal const int ByRefLike = 1 << 16;
        internal const int TypeDefinition = 1 << 23;
        // No type is both a pointer and a by-reference type: the two together mark a function pointer type, whose
        // rank field is 1 when its calling convention is unmanaged.
        internal const int FunctionPointer = ByReference | Pointer;
        // No generic parameter is both a type's and a method's: the two together mark a type that an edit of the running
        // program took away (RuntimeTypeTable.IsRemoved).
        internal const int Removed = GenericTypeParameter | GenericMethodParameter;
        internal const int ArrayRankShift = 17;
        internal const int ArrayRankMask = 0x3f;
    }


    public readonly partial struct RuntimeTypeHandle : IEquatable<RuntimeTypeHandle>
    {
        // Handles are opaque semantic IDs, not dereferenceable host addresses: Type.TypeHandle
        // reinterprets the type's ID as its handle. The ID is the struct's one field, so a copy of
        // the handle keeps all of it, as the compiler's 4-byte view of the type assumes.
#pragma warning disable CS0649 // Written only through Type.TypeHandle's reinterpretation.
        private readonly int _semanticId;
#pragma warning restore CS0649

        private int SemanticId => _semanticId;

        public nint Value => SemanticId;
        public override int GetHashCode() => SemanticId;
        public override bool Equals(object? obj) => obj is RuntimeTypeHandle handle && Equals(handle);
        public bool Equals(RuntimeTypeHandle handle) => SemanticId == handle.SemanticId;
        public static bool operator ==(RuntimeTypeHandle left, object? right) => left.Equals(right);
        public static bool operator ==(object? left, RuntimeTypeHandle right) => right.Equals(left);
        public static bool operator !=(RuntimeTypeHandle left, object? right) => !left.Equals(right);
        public static bool operator !=(object? left, RuntimeTypeHandle right) => !right.Equals(left);
    }

    // Method and field handles carry the same opaque native-width IDs; identity and hashing use
    // them as upstream uses its runtime pointers. They are never dereferenced.
    public readonly partial struct RuntimeMethodHandle : IEquatable<RuntimeMethodHandle>
    {
        private readonly nint _value;

        internal RuntimeMethodHandle(nint value) => _value = value;

        public nint Value => _value;
        public override int GetHashCode() => HashCode.Combine(Value);
        public override bool Equals([NotNullWhen(true)] object? obj) => obj is RuntimeMethodHandle handle && Equals(handle);
        public bool Equals(RuntimeMethodHandle handle) => _value == handle._value;
        public static bool operator ==(RuntimeMethodHandle left, RuntimeMethodHandle right) => left.Equals(right);
        public static bool operator !=(RuntimeMethodHandle left, RuntimeMethodHandle right) => !left.Equals(right);
    }

    public readonly partial struct RuntimeFieldHandle : IEquatable<RuntimeFieldHandle>
    {
        private readonly nint _value;

        internal RuntimeFieldHandle(nint value) => _value = value;

        public nint Value => _value;
        public override int GetHashCode() => HashCode.Combine(Value);
        public override bool Equals([NotNullWhen(true)] object? obj) => obj is RuntimeFieldHandle handle && Equals(handle);
        public bool Equals(RuntimeFieldHandle handle) => _value == handle._value;
        public static bool operator ==(RuntimeFieldHandle left, RuntimeFieldHandle right) => left.Equals(right);
        public static bool operator !=(RuntimeFieldHandle left, RuntimeFieldHandle right) => !left.Equals(right);
    }
}
