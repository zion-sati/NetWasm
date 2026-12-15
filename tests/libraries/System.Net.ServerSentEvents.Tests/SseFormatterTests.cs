// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
using coverage::System.Net.ServerSentEvents;
#else
using System.Net.ServerSentEvents;
#endif
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Net.ServerSentEvents.Tests;

// SseItem and SseFormatter on NetWasm.App; expected values are desktop .NET 11's, as in SseParserTests.
public sealed class SseFormatterTests
{
    [Test]
    public async Task ItemDefaultsAndValidation()
    {
        var plain = new SseItem<string>("d");
        await Assert.That(plain.Data).IsEqualTo("d");
        await Assert.That(plain.EventType).IsEqualTo("message");
        await Assert.That(SseParser.EventTypeDefault).IsEqualTo("message");
        await Assert.That(plain.EventId).IsNull();
        await Assert.That(plain.ReconnectionInterval).IsNull();

        var full = new SseItem<int>(3, "update") { EventId = "9", ReconnectionInterval = TimeSpan.Zero };
        await Assert.That(full.EventType).IsEqualTo("update");
        await Assert.That(full.EventId).IsEqualTo("9");
        await Assert.That(full.ReconnectionInterval).IsEqualTo(TimeSpan.Zero);

        var typeLf = SseParserTests.Catch<ArgumentException>(() => _ = new SseItem<string>("d", "a\nb"));
        await Assert.That(typeLf?.ParamName).IsEqualTo("eventType");
        var typeCr = SseParserTests.Catch<ArgumentException>(() => _ = new SseItem<string>("d", "a\rb"));
        await Assert.That(typeCr?.ParamName).IsEqualTo("eventType");

        var id = SseParserTests.Catch<ArgumentException>(() => _ = new SseItem<string>("d") { EventId = "1\r" });
        await Assert.That(id?.ParamName).IsEqualTo("EventId");

        var retry = SseParserTests.Catch<ArgumentException>(
            () => _ = new SseItem<string>("d") { ReconnectionInterval = TimeSpan.FromMilliseconds(-1) });
        await Assert.That(retry?.ParamName).IsEqualTo("ReconnectionInterval");
    }

    [Test]
    public async Task WriteAsyncWritesEachFieldAndFlushesEachEvent()
    {
        var destination = new RecordingStream();
        await SseFormatter.WriteAsync(
            Source(
                new SseItem<string>("hello"),
                new SseItem<string>("a\nb\r\nc", "evt") { EventId = "42", ReconnectionInterval = TimeSpan.FromMilliseconds(1500) },
                new SseItem<string>(""),
                new SseItem<string>("x\r"),
                new SseItem<string>("m", "message") { ReconnectionInterval = TimeSpan.FromTicks(15_000) },
                new SseItem<string>("é€")),
            destination);

        await Assert.That(destination.Text).IsEqualTo(
            "data: hello\n\n" +
            "event: evt\ndata: a\ndata: b\ndata: c\nid: 42\nretry: 1500\n\n" +
            "data: \n\n" +
            "data: x\ndata: \n\n" +
            "event: message\ndata: m\nretry: 1\n\n" +
            "data: é€\n\n");
        await Assert.That(destination.Writes).IsEqualTo(6);
        await Assert.That(destination.Flushes).IsEqualTo(6);
    }

    [Test]
    public async Task WriteAsyncOfTUsesTheItemFormatter()
    {
        var destination = new RecordingStream();
        await SseFormatter.WriteAsync(
            Source(new SseItem<int>(5, "n"), new SseItem<int>(10_000) { EventId = "big" }),
            destination,
            static (item, writer) =>
            {
                // A small item through GetSpan, a large one through GetMemory, past the writer's first buffer.
                if (item.Data < 100)
                {
                    var span = writer.GetSpan(4);
                    span[0] = (byte)('0' + item.Data);
                    writer.Advance(1);
                }
                else
                {
                    var memory = writer.GetMemory(item.Data);
                    memory.Span.Slice(0, item.Data).Fill((byte)'z');
                    writer.Advance(item.Data);
                }
            });

        var text = destination.Text;
        await Assert.That(text.StartsWith("event: n\ndata: 5\n\ndata: zzz", StringComparison.Ordinal)).IsTrue();
        await Assert.That(text.EndsWith("zzz\nid: big\n\n", StringComparison.Ordinal)).IsTrue();
        await Assert.That(text.Length).IsEqualTo(18 + 6 + 10_000 + 1 + 8 + 1);
    }

    [Test]
    public async Task WriteAsyncRejectsNullArguments()
    {
        var source = Source(new SseItem<string>("a"));
        var destination = new MemoryStream();

        var noSource = SseParserTests.Catch<ArgumentNullException>(() => SseFormatter.WriteAsync(null!, destination));
        await Assert.That(noSource?.ParamName).IsEqualTo("source");
        var noDestination = SseParserTests.Catch<ArgumentNullException>(() => SseFormatter.WriteAsync(source, null!));
        await Assert.That(noDestination?.ParamName).IsEqualTo("destination");

        Action<SseItem<string>, IBufferWriter<byte>> formatter = static (_, _) => { };
        var noSourceOfT = SseParserTests.Catch<ArgumentNullException>(
            () => SseFormatter.WriteAsync<string>(null!, destination, formatter));
        await Assert.That(noSourceOfT?.ParamName).IsEqualTo("source");
        var noDestinationOfT = SseParserTests.Catch<ArgumentNullException>(
            () => SseFormatter.WriteAsync(source, null!, formatter));
        await Assert.That(noDestinationOfT?.ParamName).IsEqualTo("destination");
        var noFormatter = SseParserTests.Catch<ArgumentNullException>(
            () => SseFormatter.WriteAsync(source, destination, null!));
        await Assert.That(noFormatter?.ParamName).IsEqualTo("itemFormatter");
    }

    [Test]
    public async Task CanceledWriteThrows()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var destination = new RecordingStream();

        var canceled = await SseParserTests.CatchAsync<OperationCanceledException>(
            () => SseFormatter.WriteAsync(Source(new SseItem<string>("a")), destination, cancellation.Token));

        await Assert.That(canceled).IsNotNull();
        await Assert.That(destination.Text).IsEqualTo("");
    }

    [Test]
    public async Task FormattedEventsParseBack()
    {
        var destination = new MemoryStream();
        await SseFormatter.WriteAsync(
            Source(
                new SseItem<string>("one\ntwo", "first") { EventId = "a", ReconnectionInterval = TimeSpan.FromSeconds(2) },
                new SseItem<string>("three") { EventId = "b" }),
            destination);
        destination.Position = 0;

        var parsed = await SseParserTests.ParseAsync(destination.ToArray(), useAsync: true, chunk: 3);

        await Assert.That(parsed.Items).IsEqualTo("first|one\\ntwo|a|20000000 ; message|three|b|-");
        await Assert.That(parsed.LastEventId).IsEqualTo("b");
        await Assert.That(parsed.ReconnectionInterval).IsEqualTo(TimeSpan.FromSeconds(2));
    }

    private static async IAsyncEnumerable<SseItem<T>> Source<T>(params SseItem<T>[] items)
    {
        foreach (var item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    // A write-only stream that records its text and counts its writes and flushes; a canceled token cancels them.
    private sealed class RecordingStream : Stream
    {
        private readonly MemoryStream _bytes = new();

        public int Writes { get; private set; }
        public int Flushes { get; private set; }
        public string Text => Encoding.UTF8.GetString(_bytes.ToArray());

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _bytes.Length;
        public override long Position { get => _bytes.Length; set => throw new NotSupportedException(); }

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Writes++;
            _bytes.Write(buffer);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return default;
        }

        public override void Flush() => Flushes++;

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Flushes++;
            return Task.CompletedTask;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
