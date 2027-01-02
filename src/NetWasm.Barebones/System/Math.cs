// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    public static partial class Math
    {
        internal static void ThrowMinMaxException<T>(T min, T max) => TrapRuntime.Trap();
    }
}
