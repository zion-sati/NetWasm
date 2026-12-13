// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;

namespace System.Runtime.CompilerServices
{
    // A delegate type's Invoke method for a type known when compiling. The compiler replaces
    // InvokeMethodHandle<TDelegate> with that Invoke's method token, so only the delegate types code
    // names carry Invoke metadata; a delegate known only at run time has none. A delegate's own
    // method (Delegate.Method) comes from the method ID it was created with.
    internal static class DelegateMetadata
    {
        internal static MethodInfo GetInvokeMethod<TDelegate>() =>
            (MethodInfo)MethodBase.GetMethodFromHandle(
                InvokeMethodHandle<TDelegate>(),
                typeof(TDelegate).TypeHandle)!;

        // Delegate.DynamicInvoke on a delegate whose type the call site names; the compiler calls
        // this in its place.
        internal static object? DynamicInvoke<TDelegate>(Delegate target, object?[]? args) =>
            RuntimeMemberExecution.InvokeDelegate(
                GetInvokeMethod<TDelegate>(),
                target ?? throw new NullReferenceException(),
                args);

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern RuntimeMethodHandle InvokeMethodHandle<TDelegate>();

        // Delegate.Method of a delegate created with ldftn or ldvirtftn: its method ID is the compiled
        // method's function index. A compiled expression's delegate names the interpreter's method it
        // calls (desktop names a DynamicMethod). No delegate of the program is known to have an ID
        // outside the table; one would throw rather than name a wrong method.
        internal static MethodInfo GetMethod(int methodId) =>
            MethodOf(methodId) ?? throw new PlatformNotSupportedException(
                "Delegate.Method is not available for this delegate: it calls no method a delegate " +
                "of the program can be created over.");

        // The compiler emits this as a search of the program's possible delegate targets, keyed by
        // function index, for the target's static MethodInfo: no allocation, and the same object
        // every time. Its presence is what gives every possible target a MethodInfo, so a program
        // that never reads Delegate.Method carries none of them.
        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern MethodInfo? MethodOf(int methodId);

        // The Invoke of a delegate's own type, for DynamicInvoke through Delegate: the compiler emits
        // this as a search of the program's delegate types by type id, each case that type's Invoke
        // whose signature the DynamicInvoke profile runs; null for any other. Its presence is what
        // gives each delegate type's Invoke a MethodInfo.
        [MethodImpl(MethodImplOptions.InternalCall)]
        internal static extern MethodInfo? InvokeMethodOf(Delegate target);

        internal static NotSupportedException UnsupportedDynamicInvoke() => new(
            "The delegate signature is outside the executable DynamicInvoke profile.");

        // What InvokeMethodHandle becomes for a type argument that is not a concrete delegate type.
        internal static RuntimeMethodHandle ThrowNotDelegate() =>
            throw new ArgumentException("The type must be a concrete delegate type.");

        internal static PlatformNotSupportedException UnknownDelegateType() => new(
            "A delegate's Invoke metadata is available only for a delegate type known when compiling, " +
            "such as a variable of that delegate type; this delegate's type is known only at run time.");
    }
}
