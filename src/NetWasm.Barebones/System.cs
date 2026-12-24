// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The System library of a barebones program (NetWasmBarebones): what C# itself asks for, and the attributes that import, export
// and lay out what crosses the module's edge. C# finds its own types, such as Nullable<T>, only here, so a program that needs
// more of them names a library of its own with NetWasmBarebonesSystemLibrary. Nothing here allocates or needs a runtime.

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
namespace System
{
    public class Object { public Object() { } }
    public abstract class ValueType { }
    public abstract class Enum : ValueType { }
    public struct Void { }
    public struct Boolean { }
    public struct Char { public const char MinValue = '\0'; public const char MaxValue = '\uFFFF'; }
    public struct SByte { public const sbyte MinValue = -128; public const sbyte MaxValue = 127; }
    public struct Byte { public const byte MinValue = 0; public const byte MaxValue = 255; }
    public struct Int16 { public const short MinValue = -32768; public const short MaxValue = 32767; }
    public struct UInt16 { public const ushort MinValue = 0; public const ushort MaxValue = 65535; }
    public struct Int32 { public const int MinValue = -2147483648; public const int MaxValue = 2147483647; }
    public struct UInt32 { public const uint MinValue = 0; public const uint MaxValue = 4294967295; }
    public struct Int64 { public const long MinValue = -9223372036854775808; public const long MaxValue = 9223372036854775807; }
    public struct UInt64 { public const ulong MinValue = 0; public const ulong MaxValue = 18446744073709551615; }
    public struct IntPtr { }
    public struct UIntPtr { }
    public struct Single { }
    public struct Double { }
    public abstract class Array { }
    // An attribute's arguments name types: UnmanagedCallersOnly's CallConvs does.
    public abstract class Type { }
    // C# looks for these even to compare a byte with a character. A program that makes a delegate is told where.
    public abstract class Delegate { }
    public abstract class MulticastDelegate : Delegate { }

    public sealed class String
    {
        [System.Runtime.CompilerServices.IndexerName("Chars")]
        public extern char this[int index] { get; }

        public extern int Length { get; }
    }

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
        public static implicit operator Nullable<T>(T value) => new Nullable<T>(value);
        public static explicit operator T(Nullable<T> value) => value.Value;
    }

    // C# accepts `throw` and `catch` only with it, and nwc then names each one: a barebones program has no exceptions.
    public class Exception { }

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

namespace System.Reflection
{
    // C# marks a type that has an indexer with it.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
    public sealed class DefaultMemberAttribute : Attribute { public DefaultMemberAttribute(string memberName) { } }
}

namespace System.Runtime.CompilerServices
{
    // `fixed (char* text = "...")` adds it to the string's address: a string's type and its length come before its characters.
    public static class RuntimeHelpers { public static unsafe int OffsetToStringData => sizeof(void*) + sizeof(int); }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class IndexerNameAttribute : Attribute { public IndexerNameAttribute(string indexerName) { } }

    // Extension methods.
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class ExtensionAttribute : Attribute { }

    // C# accepts `delegate* unmanaged` without a calling convention only with it.
    public static class RuntimeFeature { public const string UnmanagedSignatureCallingConvention = "UnmanagedSignatureCallingConvention"; }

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

    // `init` properties, `volatile` fields.
    public static class IsExternalInit { }
    public static class IsVolatile { }

    public enum MethodImplOptions { NoInlining = 8, AggressiveInlining = 256 }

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
