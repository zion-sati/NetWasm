// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitStampedFileReader : IUnitStampedFileReader
{
    public UnitStampedFile? Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        // Both reads ask for all they want, so a buffer between would only be copied from.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 0);
        if (file.Length < UnitCompileStamp.Size) return null;
        var bytes = new byte[checked((int)(file.Length - UnitCompileStamp.Size))];
        file.ReadExactly(bytes);
        Span<byte> stamp = stackalloc byte[UnitCompileStamp.Size];
        file.ReadExactly(stamp);
        return new(bytes, new(stamp));
    }
}
