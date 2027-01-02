// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Hosting;

/// <param name="output">Gets one line of JSON for each answer.</param>
internal sealed class ServerWriter(Stream output) : IServerWriter
{
    // Of a whole message, as the server takes it, and of one line for the user.
    public const int Longest = 64 << 10;
    public const int LongestLine = 4 << 10;

    public async Task WriteAsync(Answer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var shown = answer with { Lines = [.. answer.Lines.Select(static line => line.Length <= LongestLine ? line : line[..LongestLine] + "...")] };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(shown, AnswerJsonContext.Default.Answer);
        // The first errors are those that count.
        for (var count = shown.Lines.Length / 2; bytes.Length >= Longest; count /= 2)
        {
            var cut = shown with { Lines = [.. shown.Lines.Take(count), $"... and {answer.Lines.Length - count} more"] };
            bytes = JsonSerializer.SerializeToUtf8Bytes(cut, AnswerJsonContext.Default.Answer);
        }
        // JSON has no line break of its own.
        await output.WriteAsync((byte[])[.. bytes, (byte)'\n']).ConfigureAwait(false);
        await output.FlushAsync().ConfigureAwait(false);
    }
}
