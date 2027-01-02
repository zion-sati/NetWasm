// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.ProgramCopies;

internal sealed class FileContentComparer : IFileContentComparer
{
    private const int Piece = 1 << 20;

    public bool Equal(Stream first, Stream second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var (one, other) = (new byte[Piece], new byte[Piece]);
        while (true)
        {
            var length = first.ReadAtLeast(one, Piece, throwOnEndOfStream: false);
            if (second.ReadAtLeast(other, Piece, throwOnEndOfStream: false) != length || !one.AsSpan(0, length).SequenceEqual(other.AsSpan(0, length)))
                return false;
            if (length < Piece) return true;
        }
    }
}
