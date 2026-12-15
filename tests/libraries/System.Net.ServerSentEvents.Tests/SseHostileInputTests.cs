// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
using coverage::System.Net.ServerSentEvents;
#else
using System.Net.ServerSentEvents;
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Net.ServerSentEvents.Tests;

// Input a server or a caller does not control: field injection through data, malformed UTF-8, NUL bytes, very long
// lines and events, many events, and a stream that fails partway. Expected values are desktop .NET 11's.
public sealed class SseHostileInputTests
{
    [Test]
    public async Task DataCannotInjectFieldsThroughTheFormatter()
    {
        // Line breaks in data become further data lines, so a caller's text cannot start an event, id or retry field
        // or end the event early.
        var destination = new MemoryStream();
        await SseFormatter.WriteAsync(
            Source(new SseItem<string>("x\nevent: evil\r\nid: 9\rretry: 1\n\ndata: second")),
            destination);

        var text = Encoding.UTF8.GetString(destination.ToArray());
        await Assert.That(text).IsEqualTo(
            "data: x\ndata: event: evil\ndata: id: 9\ndata: retry: 1\ndata: \ndata: data: second\n\n");

        var parsed = await SseParserTests.ParseAsync(destination.ToArray(), useAsync: true, chunk: 4096);
        await Assert.That(parsed.Items).IsEqualTo("message|x\\nevent: evil\\nid: 9\\nretry: 1\\n\\ndata: second|-|-");
        await Assert.That(parsed.LastEventId).IsEqualTo("");
        await Assert.That(parsed.ReconnectionInterval).IsEqualTo(Timeout.InfiniteTimeSpan);
    }

    [Test]
    public async Task TypeAndIdCannotCarryLineBreaks()
    {
        foreach (var value in new[] { "a\n", "\rb", "a\r\nb", "\n" })
        {
            await Assert.That(SseParserTests.Catch<ArgumentException>(() => _ = new SseItem<string>("d", value))).IsNotNull();
            await Assert.That(SseParserTests.Catch<ArgumentException>(() => _ = new SseItem<string>("d") { EventId = value }))
                .IsNotNull();
        }

        // Other control characters are not line breaks and are written as given.
        var destination = new MemoryStream();
        await SseFormatter.WriteAsync(Source(new SseItem<string>("d", "t\tx") { EventId = "\u2028" }), destination);
        await Assert.That(Encoding.UTF8.GetString(destination.ToArray())).IsEqualTo("event: t\tx\ndata: d\nid: \u2028\n\n");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task MalformedUtf8DecodesToReplacementCharacters(bool useAsync)
    {
        // A lone continuation byte, a truncated sequence, an overlong encoding and a surrogate's encoding.
        var bytes = new List<byte>();
        bytes.AddRange(Encoding.UTF8.GetBytes("event: \u00e9"));
        bytes.Add(0xFF);
        bytes.AddRange(Encoding.UTF8.GetBytes("\ndata: a"));
        bytes.AddRange(new byte[] { 0x80, 0xE2, 0x82, 0xC0, 0xAF, 0xED, 0xA0, 0x80 });
        bytes.AddRange(Encoding.UTF8.GetBytes("z\nid: \u00ff"));
        bytes.Add(0xC3);
        bytes.AddRange(Encoding.UTF8.GetBytes("\n\n"));

        var parsed = await SseParserTests.ParseAsync(bytes.ToArray(), useAsync, chunk: 3);

        await Assert.That(parsed.Items).IsEqualTo(
            "\u00e9\uFFFD|a\uFFFD\uFFFD\uFFFD\uFFFD\uFFFD\uFFFD\uFFFDz|\u00ff\uFFFD|-");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task NulBytesAreDataButNotIds(bool useAsync)
    {
        var parsed = await SseParserTests.ParseAsync("id: ok\nevent: t\0t\ndata: a\0b\n\nid: \0\ndata: c\n\n", useAsync, chunk: 2);

        await Assert.That(parsed.Items).IsEqualTo("t\0t|a\0b|ok|- ; message|c|-|-");
        await Assert.That(parsed.LastEventId).IsEqualTo("ok");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task OneMegabyteLineAndTenThousandDataLines(bool useAsync)
    {
        var line = new string('q', 1 << 20);
        var many = new StringBuilder();
        for (var i = 0; i < 10_000; i++)
        {
            many.Append("data: ").Append(i % 10).Append('\n');
        }

        var parser = SseParser.Create(
            new SseParserTests.ChunkedStream(Encoding.UTF8.GetBytes("data: " + line + "\n\n" + many + "\n"), 65_536));
        var lengths = new List<int>();
        string? last = null;
        await foreach (var item in SseParserTests.Items(parser, useAsync))
        {
            lengths.Add(item.Data.Length);
            last = item.Data;
        }

        await Assert.That(string.Join(",", lengths)).IsEqualTo("1048576,19999");
        await Assert.That(last!.Substring(0, 9)).IsEqualTo("0\n1\n2\n3\n4");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ManyEmptyEventsAndBlankLines(bool useAsync)
    {
        var text = new StringBuilder();
        for (var i = 0; i < 100_000; i++)
        {
            text.Append("data:\n\n\n");
        }

        var parser = SseParser.Create(new SseParserTests.ChunkedStream(Encoding.UTF8.GetBytes(text.ToString()), 4096));
        var count = 0;
        await foreach (var item in SseParserTests.Items(parser, useAsync))
        {
            if (item.Data.Length != 0)
            {
                count = -1;
                break;
            }
            count++;
        }

        await Assert.That(count).IsEqualTo(100_000);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task StreamFailureEndsTheEnumeration(bool useAsync)
    {
        var parser = SseParser.Create(new FailingStream(Encoding.UTF8.GetBytes("data: a\n\ndata: b\n\n"), failAfter: 12));
        var seen = new List<string>();
        var failure = await SseParserTests.CatchAsync<IOException>(async () =>
        {
            await foreach (var item in SseParserTests.Items(parser, useAsync))
            {
                seen.Add(item.Data);
            }
        });

        await Assert.That(failure?.Message).IsEqualTo("connection reset");
        await Assert.That(string.Join(",", seen)).IsEqualTo("a");
        // The parser stays used: a retry needs a new parser over a new stream.
        await Assert.That(SseParserTests.Catch<InvalidOperationException>(() => parser.Enumerate().GetEnumerator().MoveNext()))
            .IsNotNull();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task OnlyLineBreaksOrCommentsGiveNoEvents(bool useAsync)
    {
        await Assert.That((await SseParserTests.ParseAsync("\r\n\r\n\n\r\r", useAsync, 1)).Items).IsEqualTo("");
        await Assert.That((await SseParserTests.ParseAsync(":a\n:b\r\n:\r\n\n", useAsync, 1)).Items).IsEqualTo("");
        await Assert.That((await SseParserTests.ParseAsync("\uFEFF", useAsync, 1)).Items).IsEqualTo("");
    }

    [Test]
    public async Task ItemParserExceptionPropagates()
    {
        var parser = SseParser.Create<int>(new MemoryStream(Encoding.UTF8.GetBytes("data: a\n\n")),
            static (_, _) => throw new FormatException("bad payload"));

        var failure = await SseParserTests.CatchAsync<FormatException>(async () =>
        {
            await foreach (var item in parser.EnumerateAsync())
            {
            }
        });

        await Assert.That(failure?.Message).IsEqualTo("bad payload");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LargestRetryRoundTrips(bool useAsync)
    {
        var destination = new MemoryStream();
        await SseFormatter.WriteAsync(
            Source(new SseItem<string>("a") { ReconnectionInterval = TimeSpan.MaxValue }, new SseItem<string>("b") { ReconnectionInterval = TimeSpan.Zero }),
            destination);

        await Assert.That(Encoding.UTF8.GetString(destination.ToArray()))
            .IsEqualTo("data: a\nretry: 922337203685477\n\ndata: b\nretry: 0\n\n");
        var parsed = await SseParserTests.ParseAsync(destination.ToArray(), useAsync, chunk: 7);
        await Assert.That(parsed.Items).IsEqualTo("message|a|-|9223372036854775807 ; message|b|-|0");
    }

#if COVERAGE
    // The parser caps its buffers at 1 GiB (upstream's private _maxBufferSize). These tests lower the cap by
    // reflection, on desktop against the port's source only, so the limit's error path runs without 1 GiB of input.
    [Test]
    [Arguments(false, "data: " + "0123456789012345678901234567890123456789012345678901234567890123456789\n\n")]
    [Arguments(true, "data: " + "0123456789012345678901234567890123456789012345678901234567890123456789\n\n")]
    [Arguments(false, "data: 0123456789012345678901234567890123\ndata: 0123456789012345678901234567890123\n\n")]
    [Arguments(true, "data: 0123456789012345678901234567890123\ndata: 0123456789012345678901234567890123\n\n")]
    public async Task BufferCapStopsOversizedLinesAndData(bool useAsync, string text)
    {
        var parser = SseParser.Create(new SseParserTests.ChunkedStream(Encoding.UTF8.GetBytes(text), 1));
        typeof(SseParser<string>)
            .GetField("_maxBufferSize", global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.NonPublic)!
            .SetValue(parser, 64);

        var failure = await SseParserTests.CatchAsync<InvalidDataException>(async () =>
        {
            await foreach (var item in SseParserTests.Items(parser, useAsync))
            {
            }
        });

        await Assert.That(failure?.Message).IsEqualTo("SSE data exceeds maximum allowed length.");
    }
#endif

    private static async IAsyncEnumerable<SseItem<string>> Source(params SseItem<string>[] items)
    {
        foreach (var item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    // Hands out its bytes, then throws IOException once failAfter bytes have been read.
    private sealed class FailingStream(byte[] bytes, int failAfter) : Stream
    {
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => bytes.Length;
        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_position >= failAfter)
            {
                throw new IOException("connection reset");
            }
            var count = Math.Min(Math.Min(buffer.Length, failAfter - _position), 5);
            bytes.AsSpan(_position, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(Read(buffer.Span));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer, offset, count));

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
