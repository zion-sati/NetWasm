// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Writes over the stamp alone. Whoever reads the file meanwhile finds the one compile, the other, or neither, and with either of
/// the last two no kept compile, as the facts are gone until every file has its stamp.
/// </summary>
internal sealed class UnitFileRestamper : IUnitFileRestamper
{
    public bool Restamp(string path, Guid from, Guid to)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, bufferSize: 0);
            if (file.Length < UnitCompileStamp.Size) return false;
            file.Seek(-UnitCompileStamp.Size, SeekOrigin.End);
            Span<byte> stamp = stackalloc byte[UnitCompileStamp.Size];
            file.ReadExactly(stamp);
            if (new Guid(stamp) != from) return false;
            file.Seek(-UnitCompileStamp.Size, SeekOrigin.End);
            UnitCompileStamp.Write(file, to);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
