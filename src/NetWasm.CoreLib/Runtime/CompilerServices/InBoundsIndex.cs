// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.CompilerServices
{
    // The compiler's mark on an index it has shown lies within an array's bounds, so an access of that array at the
    // result needs no IndexOutOfRangeException or NullReferenceException check: loop versioning wraps the indexes of
    // the element accesses a test ahead of the loop covered. A call compiles to nothing; the body only says what it
    // returns.
    internal static class InBoundsIndex
    {
        internal static int Of<T>(int index, T[] array) => index;
    }
}
