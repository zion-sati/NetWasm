// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The System library of a barebones program (NetWasmBarebones): what C# itself asks for, and the attributes that import, export
// and lay out what crosses the module's edge. C# finds its own types, such as Nullable<T>, only here, so a program that needs
// more of them names a library of its own with NetWasmBarebonesSystemLibrary. Only NetWasm.ObjectAllocator, which new calls, allocates, and nothing needs a runtime.

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
namespace System
{
    public abstract class ValueType { }
    public abstract class Enum : ValueType { }
    public struct Void { }
    public abstract partial class Array { public extern int Length { get; } }

    // C# names an array initializer's data with it.
    public struct RuntimeFieldHandle { }
    // C# looks for these even to compare a byte with a character. A program that makes a delegate is told where.
    public abstract class Delegate { }
    public abstract class MulticastDelegate : Delegate { }

    public struct Nullable<T> where T : struct
    {
        private readonly bool _hasValue;
        private readonly T _value;

        public Nullable(T value)
        {
            _value = value;
            _hasValue = true;
        }

        public readonly bool HasValue => _hasValue;

        // A null has no value, so asking for it divides by zero: a barebones program stops at a failed check.
        public readonly T Value
        {
            get
            {
                _ = 1 / (_hasValue ? 1 : 0);
                return _value;
            }
        }

        public readonly T GetValueOrDefault() => _value;
        public readonly T GetValueOrDefault(T defaultValue) => _hasValue ? _value : defaultValue;
        public override readonly int GetHashCode() => _hasValue ? Collections.Generic.EqualityComparer<T>.Default.GetHashCode(_value) : 0;
        public static implicit operator Nullable<T>(T value) => new Nullable<T>(value);
        public static explicit operator T(Nullable<T> value) => value.Value;
    }

    public abstract class Attribute { }

    [Flags]
    public enum AttributeTargets
    {
        Assembly = 1,
        Module = 2,
        Class = 4,
        Struct = 8,
        Enum = 16,
        Constructor = 32,
        Method = 64,
        Property = 128,
        Field = 256,
        Event = 512,
        Interface = 1024,
        Parameter = 2048,
        Delegate = 4096,
        ReturnValue = 8192,
        GenericParameter = 16384,
        All = 32767,
    }

    // What `using` calls.
    public interface IDisposable { void Dispose(); }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AttributeUsageAttribute : Attribute
    {
        public AttributeUsageAttribute(AttributeTargets validOn) { }
        public bool AllowMultiple { get => false; set { } }
        public bool Inherited { get => false; set { } }
    }

    [AttributeUsage(AttributeTargets.Enum, Inherited = false)]
    public sealed class FlagsAttribute : Attribute { }
}

// C# asks for these to loop over an array with foreach, which it compiles to a loop over the indexes.
namespace System.Collections
{
    public interface IEnumerable { IEnumerator GetEnumerator(); }
    public interface IEnumerator { object Current { get; } bool MoveNext(); void Reset(); }
}

namespace System.Collections.Generic
{
    public interface IEnumerable<out T> : IEnumerable { new IEnumerator<T> GetEnumerator(); }
    public interface IEnumerator<out T> : IEnumerator, IDisposable { new T Current { get; } }
}

namespace System.Reflection
{
    // C# marks a type that has an indexer with it.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
    public sealed class DefaultMemberAttribute : Attribute { public DefaultMemberAttribute(string memberName) { } }
}

namespace System.Runtime.CompilerServices
{
    // They tell C# which type takes the parts of an interpolated string, and which arguments it is made with.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class InterpolatedStringHandlerAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class InterpolatedStringHandlerArgumentAttribute : Attribute
    {
        public InterpolatedStringHandlerArgumentAttribute(string argument) { }
    }

    // `fixed (char* text = "...")` adds it to the string's address: a string's type and its length come before its characters.
    public static class RuntimeHelpers
    {
        public static unsafe int OffsetToStringData => sizeof(void*) + sizeof(int);

        // What an array initializer calls.
        public static extern void InitializeArray(Array array, RuntimeFieldHandle fldHandle);

        // What a span of constants calls.
        public static extern ReadOnlySpan<T> CreateSpan<T>(RuntimeFieldHandle fldHandle);

        public static extern bool IsReferenceOrContainsReferences<T>();

        internal static extern bool IsKnownConstant(double value);
        internal static extern bool IsKnownConstant(float value);

        // ToString() of a value whose type does not declare it.
        internal static string ValueTypeToString<T>(ref T value) where T : struct => NetWasm.Unsupported.Text();
    }

    // C# marks a field that is a buffer in the object, `fixed int state[56]`, and its type with them.
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class FixedBufferAttribute : Attribute { public FixedBufferAttribute(Type elementType, int length) { } }

    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class UnsafeValueTypeAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class IndexerNameAttribute : Attribute { public IndexerNameAttribute(string indexerName) { } }

    // Extension methods.
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class ExtensionAttribute : Attribute { }

    // C# accepts `delegate* unmanaged` without a calling convention only with it.
    public static class RuntimeFeature
    {
        public const string ByRefFields = "ByRefFields";
        public const string NumericIntPtr = "NumericIntPtr";
        public const string ByRefLikeGenerics = "ByRefLikeGenerics";
        public const string UnmanagedSignatureCallingConvention = "UnmanagedSignatureCallingConvention";
        public const string InlineArrayTypes = "InlineArrayTypes";

        // `static abstract` members.
        public const string VirtualStaticsInInterfaces = "VirtualStaticsInInterfaces";
    }

    // C# marks a `required` member and its type with the first, and with the second what a compiler that knows nothing of it may not call.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
    public sealed class RequiredMemberAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    public sealed class CompilerFeatureRequiredAttribute : Attribute { public CompilerFeatureRequiredAttribute(string featureName) { } }

    // A struct of so many values. C# makes one for `Span<int> span = [a, b]` and for `params ReadOnlySpan<int>`, which would
    // otherwise be a new array.
    [AttributeUsage(AttributeTargets.Struct)]
    public sealed class InlineArrayAttribute : Attribute { public InlineArrayAttribute(int length) { } }

    // The calling conventions of `delegate* unmanaged[Cdecl]` and UnmanagedCallersOnly's CallConvs. WebAssembly has one, so they
    // all mean the same.
    public class CallConvCdecl { }
    public class CallConvStdcall { }
    public class CallConvThiscall { }
    public class CallConvFastcall { }
    public class CallConvSuppressGCTransition { }

    // A method that runs when the host instantiates the module.
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class ModuleInitializerAttribute : Attribute { }

    // A static extern method with it is the member that Name gives of its first parameter's type, whatever its accessibility.
    public enum UnsafeAccessorKind { Constructor, Method, StaticMethod, Field, StaticField }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class UnsafeAccessorAttribute : Attribute
    {
        public UnsafeAccessorAttribute(UnsafeAccessorKind kind) { }
        public UnsafeAccessorKind Kind => default;
        public string Name { get; set; }
    }

    // The names that a tuple's elements have in a signature.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field |
        AttributeTargets.Event | AttributeTargets.Parameter | AttributeTargets.ReturnValue)]
    public sealed class TupleElementNamesAttribute : Attribute { public TupleElementNamesAttribute(string[] transformNames) { } }

    // `init` properties, `volatile` fields.
    public static class IsExternalInit { }
    public static class IsVolatile { }

    public enum MethodImplOptions { NoInlining = 8, AggressiveInlining = 256, InternalCall = 4096 }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor, Inherited = false)]
    public sealed class MethodImplAttribute : Attribute { public MethodImplAttribute(MethodImplOptions methodImplOptions) { } }
}

namespace System.Runtime.InteropServices
{
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DllImportAttribute : Attribute
    {
        public string EntryPoint;
        public DllImportAttribute(string dllName) { }
    }

    // [DllImport("x")] with this imports the function from the module named x.
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class WasmImportLinkageAttribute : Attribute { }

    // The module exports the method under the name EntryPoint gives. Without a name the program only takes its address.
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class UnmanagedCallersOnlyAttribute : Attribute
    {
        public Type[] CallConvs;
        public string EntryPoint;
    }

    public enum LayoutKind { Sequential = 0, Explicit = 2, Auto = 3 }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class StructLayoutAttribute : Attribute
    {
        public int Pack;
        public int Size;
        public StructLayoutAttribute(LayoutKind layoutKind) { }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class FieldOffsetAttribute : Attribute { public FieldOffsetAttribute(int offset) { } }

    // `in` parameters and the `unmanaged` constraint.
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class InAttribute : Attribute { }
    public enum UnmanagedType { }
}
