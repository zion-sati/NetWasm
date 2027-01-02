// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/SearchValues/Strings/StringSearchValuesAhoCorasick.cs

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Buffers
{
    internal sealed class StringSearchValuesAhoCorasick<TCaseSensitivity, TFastScanVariant> : StringSearchValuesBase
        where TCaseSensitivity : struct, StringSearchValuesHelper.ICaseSensitivity
        where TFastScanVariant : struct, AhoCorasick.IFastScan
    {
        private readonly AhoCorasick _ahoCorasick;

        public StringSearchValuesAhoCorasick(AhoCorasick ahoCorasick, HashSet<string> uniqueValues) : base(uniqueValues) =>
            _ahoCorasick = ahoCorasick;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal override int IndexOfAnyMultiString(ReadOnlySpan<char> span) =>
            _ahoCorasick.IndexOfAny<TCaseSensitivity, TFastScanVariant>(span);
    }
}
