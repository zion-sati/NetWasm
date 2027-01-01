// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.CompilerServices
{
    // What a method returns that the compiler has changed to return, after its result, the values it wrote to its caller's
    // variables. They are ref structs so that a value may be one, a span for example. Only the compiler names them.
    internal readonly ref struct ReturnedValues<T1, T2>(T1 item1, T2 item2)
        where T1 : allows ref struct
        where T2 : allows ref struct
    {
        internal readonly T1 Item1 = item1;
        internal readonly T2 Item2 = item2;
    }

    internal readonly ref struct ReturnedValues<T1, T2, T3>(T1 item1, T2 item2, T3 item3)
        where T1 : allows ref struct
        where T2 : allows ref struct
        where T3 : allows ref struct
    {
        internal readonly T1 Item1 = item1;
        internal readonly T2 Item2 = item2;
        internal readonly T3 Item3 = item3;
    }

    internal readonly ref struct ReturnedValues<T1, T2, T3, T4>(T1 item1, T2 item2, T3 item3, T4 item4)
        where T1 : allows ref struct
        where T2 : allows ref struct
        where T3 : allows ref struct
        where T4 : allows ref struct
    {
        internal readonly T1 Item1 = item1;
        internal readonly T2 Item2 = item2;
        internal readonly T3 Item3 = item3;
        internal readonly T4 Item4 = item4;
    }
}
