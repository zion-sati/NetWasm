// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.Hosting.Execution;

internal sealed class TemporaryResultChannelFactory(string directory) : ITemporaryResultChannelFactory
{
    // TMPDIR may be relative or contain "..", and the launcher takes only a full path in its shortest form.
    private readonly string _directory = Path.GetFullPath(directory ?? throw new ArgumentNullException(nameof(directory)));

    public ITemporaryResultChannel Create() => new TemporaryResultChannel(
        Path.Combine(_directory, $"netwasm-{Guid.NewGuid():N}.result.json"));
}

internal sealed class TemporaryResultChannel(string path) : ITemporaryResultChannel
{
    public string Path { get; } = path;

    public async ValueTask<ReadOnlyMemory<byte>> ReadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(Path, cancellationToken).ConfigureAwait(false);
        }
        catch (FileNotFoundException exception)
        {
            throw new InvalidDataException(
                "The NetWasm artifact host did not complete its structured result channel.",
                exception);
        }
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            File.Delete(Path);
        }
        catch (DirectoryNotFoundException)
        {
        }

        return ValueTask.CompletedTask;
    }
}
