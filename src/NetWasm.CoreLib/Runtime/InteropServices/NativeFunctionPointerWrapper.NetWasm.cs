// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// NetWasm's counterpart of native AOT's NativeFunctionPointerWrapper: the target object of a delegate over a native function.
// There each delegate type has a generated class derived from it; here the compiler provides a static method that takes it.

using System.Collections.Generic;

namespace System.Runtime.InteropServices
{
    internal sealed class NativeFunctionPointerWrapper
    {
        // One wrapper for each pointer, so that two delegates over one function are equal, as Delegate.Equals compares their
        // target objects. A program's native functions are fixed when it is linked, which bounds the table.
        private static readonly Dictionary<IntPtr, NativeFunctionPointerWrapper> s_wrappers = new();

        // The compiler's method for each delegate type reads this field.
        internal readonly IntPtr NativeFunctionPointer;

        private NativeFunctionPointerWrapper(IntPtr nativeFunctionPointer)
        {
            NativeFunctionPointer = nativeFunctionPointer;
        }

        internal static NativeFunctionPointerWrapper Of(IntPtr pointer)
        {
            if (!s_wrappers.TryGetValue(pointer, out NativeFunctionPointerWrapper? wrapper))
            {
                wrapper = new NativeFunctionPointerWrapper(pointer);
                s_wrappers.Add(pointer, wrapper);
            }
            return wrapper;
        }

        // Whether the program can make a delegate over a native function: true, for which the compiler answers false in a
        // program that never calls Marshal.GetDelegateForFunctionPointer.
        internal static bool CanExist() => true;

        // For a delegate type that is not generic the compiler gives this the body `new TDelegate(wrapper, stub)`. This one is
        // what any other type gets.
        internal static TDelegate CreateDelegate<TDelegate>(NativeFunctionPointerWrapper wrapper) =>
            throw new ArgumentException(
                typeof(TDelegate).IsGenericType ? SR.Argument_NeedNonGenericType : SR.Arg_MustBeDelegate, nameof(TDelegate));
    }
}
