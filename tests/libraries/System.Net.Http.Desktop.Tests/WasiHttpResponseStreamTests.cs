// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Net.Http.WasiHttp;

namespace NetWasm.SystemNetHttp.Tests;

// A response's body over wasi:http: canceling a read or a copy that waits ends the body.
public sealed class WasiHttpResponseStreamTests
{
    public static TheoryData<string> Waits => ["memory", "array", "copy"];

    [Theory]
    [MemberData(nameof(Waits))]
    public async Task ReadsTheBody(string how)
    {
        var body = new Body();
        body.Arrived.SetResult(3);

        Assert.Equal(3, await Start(new WasiHttpResponseStream(body), how, CancellationToken.None));
        Assert.False(body.Disposed);
    }

    [Theory]
    [MemberData(nameof(Waits))]
    public async Task ACancelledWaitEndsTheBody(string how)
    {
        var body = new Body();
        using var source = new CancellationTokenSource();
        var reading = Start(new WasiHttpResponseStream(body), how, source.Token);
        Assert.False(body.Disposed);

        source.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reading);
        Assert.Equal(source.Token, error.CancellationToken);
        Assert.True(body.Disposed);
    }

    // As on .NET, a token that was canceled before leaves the response usable.
    [Theory]
    [MemberData(nameof(Waits))]
    public async Task ATokenCancelledBeforeLeavesTheBody(string how)
    {
        var body = new Body();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Start(new WasiHttpResponseStream(body), how, new CancellationToken(canceled: true)));

        Assert.Equal((0, false), (body.Reads, body.Disposed));
    }

    [Theory]
    [MemberData(nameof(Waits))]
    public async Task AFailedReadIsNoCancel(string how)
    {
        var body = new Body();
        body.Arrived.SetException(new IOException("reset"));

        await Assert.ThrowsAsync<IOException>(() => Start(new WasiHttpResponseStream(body), how, CancellationToken.None));
        Assert.False(body.Disposed);
    }

    private static async Task<int> Start(Stream stream, string how, CancellationToken token)
    {
        switch (how)
        {
            case "memory":
                return await stream.ReadAsync(new byte[8].AsMemory(), token);
            case "array":
                return await stream.ReadAsync(new byte[8], 0, 8, token);
            default:
                var copy = new MemoryStream();
                await stream.CopyToAsync(copy, 8, token);
                return (int)copy.Length;
        }
    }

    // Gives what `Arrived` says at its first read, then ends.
    private sealed class Body : MemoryStream
    {
        public TaskCompletionSource<int> Arrived { get; } = new();

        public int Reads { get; private set; }

        public bool Disposed { get; private set; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Reads++ == 0 ? await Arrived.Task.WaitAsync(cancellationToken) : 0;

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            var buffer = new byte[bufferSize];
            for (int read; (read = await ReadAsync(buffer, cancellationToken)) != 0;) destination.Write(buffer, 0, read);
        }

        protected override void Dispose(bool disposing) => Disposed = true;
    }
}
