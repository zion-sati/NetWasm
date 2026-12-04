// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Generated from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce reference sources.
// NetWasm classifies these APIs as intentionally unsupported: they bind, and every member throws
// PlatformNotSupportedException.

namespace System.Reflection
{
    public sealed partial class ConstructorInvoker
    {
        internal ConstructorInvoker() { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public static System.Reflection.ConstructorInvoker Create(System.Reflection.ConstructorInfo constructor) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke() { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke(object? arg1) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke(object? arg1, object? arg2) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke(object? arg1, object? arg2, object? arg3) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke(object? arg1, object? arg2, object? arg3, object? arg4) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
        public object Invoke(System.Span<object?> arguments) { throw new global::System.PlatformNotSupportedException("Runtime reflection constructor invocation is unavailable on NetWasm."); }
    }
    public sealed partial class MethodInvoker
    {
        internal MethodInvoker() { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public static System.Reflection.MethodInvoker Create(System.Reflection.MethodBase method) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj, object? arg1) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj, object? arg1, object? arg2) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj, object? arg1, object? arg2, object? arg3) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj, object? arg1, object? arg2, object? arg3, object? arg4) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
        public object? Invoke(object? obj, System.Span<object?> arguments) { throw new global::System.PlatformNotSupportedException("Runtime reflection method invocation is unavailable on NetWasm."); }
    }
}
