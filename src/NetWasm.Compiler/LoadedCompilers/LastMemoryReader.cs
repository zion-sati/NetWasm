// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.IO;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LastMemoryReader : ILastMemoryReader
{
    // Longer than any number of 64 bits.
    private const int Longest = 32;

    public LastMemory? Read(string notePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(notePath);
        try
        {
            using var file = new FileStream(LastMemoryPath.Of(notePath), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var text = new byte[Longest];
            var length = file.ReadAtLeast(text, text.Length, throwOnEndOfStream: false);
            return long.TryParse(text.AsSpan(0, length), NumberStyles.None, CultureInfo.InvariantCulture, out var held) && held > 0
                ? new(held, File.GetLastWriteTimeUtc(file.SafeFileHandle))
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
