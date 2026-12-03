// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm's counterpart of upstream's Normalization.Icu.cs and Normalization.Nls.cs: the members the copied
// Normalization.cs calls. NetWasm runs the invariant globalization mode only, so normalization answers from the
// invariant and ASCII paths and never reaches ICU or NLS.

using System.Text;

namespace System.Globalization
{
    internal static partial class Normalization
    {
        private static bool IcuIsNormalized(ReadOnlySpan<char> source, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();

        private static bool NlsIsNormalized(ReadOnlySpan<char> source, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();

        private static string IcuNormalize(string strInput, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();

        private static string NlsNormalize(string strInput, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();

        private static bool IcuTryNormalize(ReadOnlySpan<char> source, Span<char> destination, out int charsWritten, NormalizationForm normalizationForm = NormalizationForm.FormC) =>
            throw new PlatformNotSupportedException();

        private static bool NlsTryNormalize(ReadOnlySpan<char> source, Span<char> destination, out int charsWritten, NormalizationForm normalizationForm = NormalizationForm.FormC) =>
            throw new PlatformNotSupportedException();

        private static int IcuGetNormalizedLength(ReadOnlySpan<char> source, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();

        private static int NlsGetNormalizedLength(ReadOnlySpan<char> source, NormalizationForm normalizationForm) =>
            throw new PlatformNotSupportedException();
    }
}
