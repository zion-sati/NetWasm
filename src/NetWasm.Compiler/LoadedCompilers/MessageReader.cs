// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;

namespace NetWasm.Compiler.LoadedCompilers;

// A message is its length in four bytes, and its bytes.
internal sealed class MessageReader : IMessageReader
{
    public byte[]? Read(Stream stream, int longest, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var time = new CancellationTokenSource(limit);
        try
        {
            var header = new byte[sizeof(int)];
            stream.ReadExactlyAsync(header, time.Token).AsTask().GetAwaiter().GetResult();
            var length = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (length < 0 || length > longest) return null;
            var message = new byte[length];
            stream.ReadExactlyAsync(message, time.Token).AsTask().GetAwaiter().GetResult();
            return message;
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            return null;
        }
    }
}
