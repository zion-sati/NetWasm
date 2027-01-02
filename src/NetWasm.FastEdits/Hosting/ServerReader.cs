// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

/// <param name="input">One message in each line.</param>
internal sealed class ServerReader(Stream input) : IServerReader
{
    // More than any message has.
    private const int Longest = 64;

    public async Task ReadAsync(ChannelWriter<ServerMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var bytes = new byte[Longest];
        var length = 0;
        try
        {
            while (await input.ReadAsync(bytes.AsMemory(length)).ConfigureAwait(false) is > 0 and var read)
            {
                length += read;
                for (int end; (end = bytes.AsSpan(0, length).IndexOf((byte)'\n')) >= 0; length -= end + 1)
                {
                    messages.TryWrite(Parse(bytes.AsSpan(0, end)));
                    bytes.AsSpan(end + 1, length - end - 1).CopyTo(bytes);
                }
                if (length == Longest) throw new InvalidDataException("The server says more than this process knows.");
            }
            messages.TryComplete();
        }
        // Whatever it is: a process that no longer hears the server has to end, so that the server asks for a build.
        catch (Exception failure)
        {
            messages.TryComplete(failure);
        }
    }

    private static ServerMessage Parse(ReadOnlySpan<byte> line) => Encoding.ASCII.GetString(line) switch
    {
        "load" => ServerMessage.Load,
        "changed" => ServerMessage.Changed,
        "files" => ServerMessage.Files,
        _ => throw new InvalidDataException("The server says something that this process does not know."),
    };
}
