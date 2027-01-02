// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class RequestReader(IMessageReader messages) : IRequestReader
{
    private readonly IMessageReader _messages = messages ?? throw new ArgumentNullException(nameof(messages));

    public LoadedCompilerRequest? Read(Stream client, TimeSpan limit)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (_messages.Read(client, LoadedCompilerRequest.Longest, limit) is not { } message) return null;
        try
        {
            return JsonSerializer.Deserialize(message, LoadedCompilerJsonContext.Default.LoadedCompilerRequest);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
