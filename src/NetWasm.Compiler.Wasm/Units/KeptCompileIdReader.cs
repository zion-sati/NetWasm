// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Reads the end of the facts, which are written last and removed first, so a compile that has them is whole.</summary>
internal sealed class KeptCompileIdReader : IKeptCompileIdReader
{
    public Guid? Read(string location)
    {
        ArgumentException.ThrowIfNullOrEmpty(location);
        try
        {
            using var file = new FileStream(UnitStoreFiles.FactsPath(location), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 0);
            if (file.Length < UnitCompileStamp.Size) return null;
            file.Seek(-UnitCompileStamp.Size, SeekOrigin.End);
            Span<byte> stamp = stackalloc byte[UnitCompileStamp.Size];
            file.ReadExactly(stamp);
            return new(stamp);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
