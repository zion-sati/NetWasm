// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The names that the files shared with NetWasm.CoreLib mention: attributes, and types only an attribute or a debugger asks for. None
// of them is in a program.
#pragma warning disable CS9113
namespace System
{
    internal sealed class CLSCompliantAttribute(bool isCompliant) : Attribute { }
    internal sealed class SpanDebugView<T> { }

    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    public sealed class ObsoleteAttribute : Attribute
    {
        public ObsoleteAttribute() { }
        public ObsoleteAttribute(string message) { }
        public ObsoleteAttribute(string message, bool error) { }
    }
}

namespace System.ComponentModel
{
    internal enum EditorBrowsableState { Always, Never, Advanced }
    internal sealed class EditorBrowsableAttribute(EditorBrowsableState state) : Attribute { }
}

namespace System.Diagnostics
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ConditionalAttribute : Attribute { public ConditionalAttribute(string conditionString) { } }

    internal sealed class StackTraceHiddenAttribute : Attribute { }
    internal sealed class DebuggerDisplayAttribute(string value) : Attribute { }
    internal sealed class DebuggerTypeProxyAttribute(Type type) : Attribute { }

    internal static class Debug
    {
        [Conditional("DEBUG_BAREBONES_LIBRARY")]
        internal static void Assert(bool condition) { }

        [Conditional("DEBUG_BAREBONES_LIBRARY")]
        internal static void Assert(bool condition, string message) { }
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    internal sealed class ConstantExpectedAttribute : Attribute { public object Min { get; set; } public object Max { get; set; } }
    internal sealed class DoesNotReturnAttribute : Attribute { }
    internal sealed class NotNullWhenAttribute(bool returnValue) : Attribute { }
}

namespace System.Runtime.CompilerServices
{
    internal sealed class IntrinsicAttribute : Attribute { }
}

namespace System.Runtime.InteropServices.Marshalling
{
    internal sealed class NativeMarshallingAttribute(Type nativeType) : Attribute { }
    internal static class ReadOnlySpanMarshaller<T, TUnmanaged> { }
    internal static class SpanMarshaller<T, TUnmanaged> { }
}

namespace System.Runtime.Versioning
{
    internal sealed class NonVersionableAttribute : Attribute { }
}
