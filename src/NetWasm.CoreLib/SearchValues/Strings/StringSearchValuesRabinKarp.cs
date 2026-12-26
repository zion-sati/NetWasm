// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/SearchValues/Strings/StringSearchValuesRabinKarp.cs

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Buffers
{
    internal abstract class StringSearchValuesRabinKarp<TCaseSensitivity> : StringSearchValuesBase
        where TCaseSensitivity : struct, StringSearchValuesHelper.ICaseSensitivity
    {
        private readonly RabinKarp _rabinKarp;

        public StringSearchValuesRabinKarp(ReadOnlySpan<string> values, HashSet<string> uniqueValues) : base(uniqueValues) =>
            _rabinKarp = new RabinKarp(values);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected int ShortInputFallback(ReadOnlySpan<char> span) =>
            _rabinKarp.IndexOfAny<TCaseSensitivity>(span);
    }
}
