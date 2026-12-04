// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm's counterpart of upstream's OrdinalCasing.Icu.cs, ICU's ordinal casing tables, which the copied Ordinal.cs and
// TextInfo.cs call outside the invariant mode. NetWasm runs the invariant globalization mode only (InvariantModeCasing),
// so these are never reached.

namespace System.Globalization
{
    internal static partial class OrdinalCasing
    {
        internal static char ToUpper(char c) => throw new PlatformNotSupportedException();

        internal static void ToUpperOrdinal(ReadOnlySpan<char> source, Span<char> destination) =>
            throw new PlatformNotSupportedException();

        internal static char ToLower(char c) => throw new PlatformNotSupportedException();

        internal static void ToLowerOrdinal(ReadOnlySpan<char> source, Span<char> destination) =>
            throw new PlatformNotSupportedException();

        internal static int CompareStringIgnoreCase(ref char strA, int lengthA, ref char strB, int lengthB) =>
            throw new PlatformNotSupportedException();

        internal static int IndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value) =>
            throw new PlatformNotSupportedException();

        internal static int LastIndexOf(ReadOnlySpan<char> source, ReadOnlySpan<char> value) =>
            throw new PlatformNotSupportedException();
    }
}
