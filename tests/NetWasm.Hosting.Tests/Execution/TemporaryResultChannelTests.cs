// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetWasm.Hosting.Execution;
using Xunit;

namespace NetWasm.Hosting.Tests.Execution;

public sealed class TemporaryResultChannelTests
{
    [Fact]
    public async Task ReadsWhatTheHostWroteAndDeletesItWhenDone()
    {
        await using var other = new TemporaryResultChannelFactory(Path.GetTempPath()).Create();
        var channel = new TemporaryResultChannelFactory(Path.GetTempPath()).Create();
        Assert.NotEqual(other.Path, channel.Path);
        await File.WriteAllBytesAsync(channel.Path, [1, 2, 3], CancellationToken.None);

        Assert.Equal([1, 2, 3], (await channel.ReadAsync(CancellationToken.None)).ToArray());

        await channel.DisposeAsync();
        Assert.False(File.Exists(channel.Path));
    }

    [Theory]
    [InlineData("results")]
    [InlineData("other/../results")]
    [InlineData("./results/")]
    public async Task TheHostGetsTheFullPathInItsShortestForm(string directory)
    {
        await using var channel = new TemporaryResultChannelFactory(directory).Create();

        Assert.Equal(Path.Combine(Environment.CurrentDirectory, "results"), Path.GetDirectoryName(channel.Path));
    }

    [Fact]
    public void ADirectoryIsRequired() =>
        Assert.Throws<ArgumentNullException>("directory", () => new TemporaryResultChannelFactory(null!));

    [Fact]
    public async Task AHostThatWroteNothingFailsTheRead()
    {
        await using var channel = new TemporaryResultChannelFactory(Path.GetTempPath()).Create();

        var failure = await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await channel.ReadAsync(CancellationToken.None));

        Assert.IsType<FileNotFoundException>(failure.InnerException);
    }

    [Fact]
    public async Task DisposesWhenItsDirectoryIsGone()
    {
        var channel = new TemporaryResultChannel(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "result.json"));

        await channel.DisposeAsync();

        Assert.False(File.Exists(channel.Path));
    }
}
