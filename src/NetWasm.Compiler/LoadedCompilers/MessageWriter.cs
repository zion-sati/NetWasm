// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class MessageWriter : IMessageWriter
{
    public bool Write(Stream stream, byte[] message, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(message);
        using var time = new CancellationTokenSource(limit);
        var bytes = new byte[sizeof(int) + message.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, message.Length);
        message.CopyTo(bytes, sizeof(int));
        try
        {
            stream.WriteAsync(bytes, time.Token).AsTask().GetAwaiter().GetResult();
            stream.Flush();
            return true;
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            return false;
        }
    }
}
