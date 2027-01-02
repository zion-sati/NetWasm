// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;

namespace System.Runtime.CompilerServices
{
    // A delegate type's Invoke method for a type known when compiling. The compiler replaces
    // InvokeMethodHandle<TDelegate> with that Invoke's method token, so only the delegate types code
    // names carry Invoke metadata; a delegate known only at run time has none.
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

        // The same for a delegate with a value-type, ref or out parameter. A null for a value type becomes a box of its default, and
        // a ref or out parameter is the inside of its box, or the element itself where it is a reference: the caller's array and the
        // boxes in it stay as they are, unless the call returns. Then its ref and out parameters' elements are new.
        internal static object? DynamicInvokeOnCopy<TDelegate>(Delegate target, object?[]? args)
        {
            if (args is null) return DynamicInvoke<TDelegate>(target, args);
            var own = new object?[args.Length];
            for (var index = 0; index < own.Length; index++) own[index] = args[index];
            var result = DynamicInvoke<TDelegate>(target, own);
            for (var index = 0; index < own.Length; index++)
            {
                // The array itself is in the place of what went by value.
                if (own[index] != own && own[index] != args[index]) args[index] = own[index];
            }
            return result;
        }

        [MethodImpl(MethodImplOptions.InternalCall)]
        private static extern RuntimeMethodHandle InvokeMethodHandle<TDelegate>();

        // What InvokeMethodHandle becomes for a type argument that is not a concrete delegate type.
        internal static RuntimeMethodHandle ThrowNotDelegate() =>
            throw new ArgumentException("The type must be a concrete delegate type.");

        internal static PlatformNotSupportedException UnknownDelegateType() => new(
            "A delegate's Invoke metadata is available only for a delegate type known when compiling, " +
            "such as a variable of that delegate type; this delegate's type is known only at run time.");
    }
}
