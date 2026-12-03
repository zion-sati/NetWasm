// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm's counterpart of upstream's CompareInfo.Icu.cs and CompareInfo.Nls.cs: the members the copied CompareInfo.cs
// calls. NetWasm runs the invariant globalization mode only (GlobalizationMode.Invariant is constant), so comparison,
// search, hashing and sort keys take CompareInfo.Invariant.cs and the ordinal paths; IcuInitSortHandle keeps upstream's
// invariant-mode answer (no sort handle) and the rest are never reached.

namespace System.Globalization
{
    public sealed partial class CompareInfo
    {
        // Upstream's IcuInitSortHandle in the invariant mode: ASCII equality is ordinal and there is no sort handle.
        private void IcuInitSortHandle(string interopCultureName) => _ = _sortHandle;

        private unsafe int IcuCompareString(ReadOnlySpan<char> string1, ReadOnlySpan<char> string2, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int IcuIndexOfCore(ReadOnlySpan<char> source, ReadOnlySpan<char> target, CompareOptions options, int* matchLengthPtr, bool fromBeginning) =>
            throw new PlatformNotSupportedException();

        private unsafe bool IcuStartsWith(ReadOnlySpan<char> source, ReadOnlySpan<char> prefix, CompareOptions options, int* matchLengthPtr) =>
            throw new PlatformNotSupportedException();

        private unsafe bool IcuEndsWith(ReadOnlySpan<char> source, ReadOnlySpan<char> suffix, CompareOptions options, int* matchLengthPtr) =>
            throw new PlatformNotSupportedException();

        private unsafe SortKey IcuCreateSortKey(string source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int IcuGetSortKey(ReadOnlySpan<char> source, Span<byte> destination, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int IcuGetSortKeyLength(ReadOnlySpan<char> source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private static bool IcuIsSortable(ReadOnlySpan<char> text) =>
            throw new PlatformNotSupportedException();

        private unsafe int IcuGetHashCodeOfString(ReadOnlySpan<char> source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private SortVersion IcuGetSortVersion() =>
            throw new PlatformNotSupportedException();

        private void NlsInitSortHandle() =>
            throw new PlatformNotSupportedException();

        internal static IntPtr NlsGetSortHandle(string cultureName) =>
            throw new PlatformNotSupportedException();

        private unsafe int NlsGetHashCodeOfString(ReadOnlySpan<char> source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int NlsCompareString(ReadOnlySpan<char> string1, ReadOnlySpan<char> string2, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int NlsIndexOfCore(ReadOnlySpan<char> source, ReadOnlySpan<char> target, CompareOptions options, int* matchLengthPtr, bool fromBeginning) =>
            throw new PlatformNotSupportedException();

        private unsafe bool NlsStartsWith(ReadOnlySpan<char> source, ReadOnlySpan<char> prefix, CompareOptions options, int* matchLengthPtr) =>
            throw new PlatformNotSupportedException();

        private unsafe bool NlsEndsWith(ReadOnlySpan<char> source, ReadOnlySpan<char> suffix, CompareOptions options, int* matchLengthPtr) =>
            throw new PlatformNotSupportedException();

        private unsafe SortKey NlsCreateSortKey(string source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int NlsGetSortKey(ReadOnlySpan<char> source, Span<byte> destination, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private unsafe int NlsGetSortKeyLength(ReadOnlySpan<char> source, CompareOptions options) =>
            throw new PlatformNotSupportedException();

        private static unsafe bool NlsIsSortable(ReadOnlySpan<char> text) =>
            throw new PlatformNotSupportedException();

        private unsafe SortVersion NlsGetSortVersion() =>
            throw new PlatformNotSupportedException();

        internal static int NlsIndexOfOrdinalCore(ReadOnlySpan<char> source, ReadOnlySpan<char> value, bool ignoreCase, bool fromBeginning) =>
            throw new PlatformNotSupportedException();

        internal static int NlsLastIndexOfOrdinalCore(string source, string value, int startIndex, int count, bool ignoreCase) =>
            throw new PlatformNotSupportedException();

        internal static int NlsCompareStringOrdinalIgnoreCase(ref char string1, int count1, ref char string2, int count2) =>
            throw new PlatformNotSupportedException();
    }
}
