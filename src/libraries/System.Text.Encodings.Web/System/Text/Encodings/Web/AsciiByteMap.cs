// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace System.Text.Encodings.Web
{
    /// <summary>
    /// A lookup map that maps individual ASCII chars to a single byte.
    /// Storing a 0 byte indicates that no mapping exists for this input.
    /// </summary>
    internal unsafe struct AsciiByteMap
    {
        private const int BufferSize = 128;
        private fixed byte Buffer[BufferSize];

        internal void InsertAsciiChar(char key, byte value)
        {
            Debug.Assert(key < BufferSize);
            Debug.Assert(value != 0);

            if (key < BufferSize)
            {
                Buffer[key] = value;
            }
        }

        /// <summary>
        /// Returns the byte <paramref name="key"/> maps to, or 0 if it is non-ASCII or has no mapping.
        /// Callers test the result rather than an out parameter, so they take no local's address.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal readonly byte Lookup(Rune key) => key.IsAscii ? Buffer[(uint)key.Value] : (byte)0;
    }
}

