// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
// There is no Equals(object) and no GetHashCode to override.
#pragma warning disable CS0660, CS0661
namespace System
{
    public struct RuntimeTypeHandle
    {
#pragma warning disable CS0169 // The number of the type, which nwc writes.
        private readonly int _type;
#pragma warning restore CS0169
    }

    // What typeof and GetType() would make, which nwc refuses with a better message than that it is missing.
    internal sealed class RuntimeType : Type { }

    // An attribute's arguments name types: UnmanagedCallersOnly's CallConvs does. A record compares its type with another's.
    public abstract class Type
    {
        public static extern Type GetTypeFromHandle(RuntimeTypeHandle handle);

        // Constant for the types of a generic method, where C# asks for them.
        public extern bool IsValueType { get; }

        // Constant for an enum.
        internal extern Type GetEnumUnderlyingType();

        internal string Name => NetWasm.Unsupported.Text();

        public static bool operator ==(Type left, Type right) => (object)left == (object)right;
        public static bool operator !=(Type left, Type right) => (object)left != (object)right;
    }
}
