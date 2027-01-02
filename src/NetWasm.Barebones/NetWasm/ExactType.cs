// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm
{
    // What nwc calls for `value.GetType() == typeof(T)` and for `!=`. An object starts with the number of its type.
    internal static unsafe class ExactType
    {
        internal static bool Is(object value, RuntimeTypeHandle type)
        {
            if (value == null) TrapRuntime.Trap();
            return **(int**)&value == *(int*)&type;
        }

        internal static bool IsNot(object value, RuntimeTypeHandle type) => !Is(value, type);

        // `value?.GetType() == typeof(T)`: a null has no type to be the same as T, and Receiver is the GetType() of a value that is there.
        internal static object Receiver(object value)
        {
            if (value == null) TrapRuntime.Trap();
            return value;
        }

        internal static bool MaybeIs(object value, RuntimeTypeHandle type) => value != null && Is(value, type);

        internal static bool MaybeIsNot(object value, RuntimeTypeHandle type) => !MaybeIs(value, type);
    }
}
