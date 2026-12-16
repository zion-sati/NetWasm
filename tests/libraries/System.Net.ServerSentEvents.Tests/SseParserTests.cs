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
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Net.ServerSentEvents.Tests;

// SseParser on NetWasm.App. Every expected value is desktop .NET 11's, which the desktop lane checks against .NET's
// own System.Net.ServerSentEvents; with COVERAGE defined, the tests run against the port's source on desktop instead.
// Each stream test runs synchronously (Enumerate) and asynchronously (EnumerateAsync), with the stream handing out
// one byte, five bytes or everything per read, so lines and line breaks split across reads.
public sealed class SseParserTests
{
    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 5)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 5)]
    [Arguments(true, 4096)]
    public async Task FieldsSetTypeIdAndRetry(bool useAsync, int chunk)
    {
        var parsed = await ParseAsync("event: greet\ndata: hello\nid: 7\nretry: 1500\n\ndata: second\n\n", useAsync, chunk);

        await Assert.That(parsed.Items).IsEqualTo("greet|hello|7|15000000 ; message|second|-|-");
        await Assert.That(parsed.LastEventId).IsEqualTo("7");
        await Assert.That(parsed.ReconnectionInterval).IsEqualTo(TimeSpan.FromMilliseconds(1500));
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 5)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 5)]
    [Arguments(true, 4096)]
    public async Task LinesEndInCrLfOrCrlf(bool useAsync, int chunk)
    {
        // CRLF, CR, LF, a CRLF then an LF, and a CR that is the stream's last byte.
        var parsed = await ParseAsync("data: a\r\n\r\ndata: b\r\rdata: c\n\ndata: d\r\n\ndata: e\r\r", useAsync, chunk);

        await Assert.That(parsed.Items).IsEqualTo("message|a|-|- ; message|b|-|- ; message|c|-|- ; message|d|-|- ; message|e|-|-");
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 4096)]
    public async Task DataLinesJoinAndOtherLinesAreIgnored(bool useAsync, int chunk)
    {
        // A comment, a field with no colon (empty value), no space after the colon, two spaces (one is kept), and
        // an unknown field.
        var parsed = await ParseAsync(": comment\ndata\ndata:x\ndata:  two spaces\nfoo: bar\n\n", useAsync, chunk);

        await Assert.That(parsed.Items).IsEqualTo("message|\\nx\\n two spaces|-|-");
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 4096)]
    public async Task EventCutOffByEndOfStreamIsDropped(bool useAsync, int chunk)
    {
        await Assert.That((await ParseAsync("data: a\n\ndata: b\n", useAsync, chunk)).Items).IsEqualTo("message|a|-|-");
        await Assert.That((await ParseAsync("data: a\n\ndata: b", useAsync, chunk)).Items).IsEqualTo("message|a|-|-");
        await Assert.That((await ParseAsync("", useAsync, chunk)).Items).IsEqualTo("");
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 4096)]
    public async Task BlankLineWithoutDataDispatchesNothing(bool useAsync, int chunk)
    {
        // A blank line with no data dispatches nothing and keeps the event type for the next event; an empty data
        // line dispatches an empty string.
        var parsed = await ParseAsync("\n\nevent: x\n\ndata: y\n\ndata:\n\n", useAsync, chunk);

        await Assert.That(parsed.Items).IsEqualTo("x|y|-|- ; message||-|-");
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 4096)]
    public async Task IdIsKeptAcrossEventsAndNulIsRejected(bool useAsync, int chunk)
    {
        var parsed = await ParseAsync("id: 1\ndata: a\n\ndata: b\n\nid\ndata: c\n\nid: bad\0x\ndata: d\n\n", useAsync, chunk);

        // The item's id is the one its own lines set; LastEventId keeps the latest accepted id, here the empty one.
        await Assert.That(parsed.Items).IsEqualTo("message|a|1|- ; message|b|-|- ; message|c||- ; message|d|-|-");
        await Assert.That(parsed.LastEventId).IsEqualTo("");
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 4096)]
    public async Task RetryTakesOnlyDigitsInRange(bool useAsync, int chunk)
    {
        var parsed = await ParseAsync(
            "retry: abc\ndata: a\n\n" +
            "retry: -5\ndata: b\n\n" +
            "retry: 0\ndata: c\n\n" +
            "retry: 922337203685477\ndata: d\n\n" +
            "retry: 922337203685476\ndata: e\n\n" +
            "retry: 99999999999999999999\ndata: f\n\n",
            useAsync,
            chunk);

        await Assert.That(parsed.Items).IsEqualTo(
            "message|a|-|- ; message|b|-|- ; message|c|-|0 ; message|d|-|9223372036854775807 ; " +
            "message|e|-|9223372036854760000 ; message|f|-|-");
        await Assert.That(parsed.ReconnectionInterval).IsEqualTo(TimeSpan.FromTicks(9223372036854760000));
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(false, 2)]
    [Arguments(false, 4096)]
    [Arguments(true, 1)]
    [Arguments(true, 2)]
    [Arguments(true, 4096)]
    public async Task LeadingByteOrderMarkIsSkipped(bool useAsync, int chunk)
    {
        // Only at the start: a later BOM is part of its line's field name, so that line is ignored.
        await Assert.That((await ParseAsync("﻿data: a\n\n﻿data: b\n\n", useAsync, chunk)).Items)
            .IsEqualTo("message|a|-|-");
        // A stream holding only part of a BOM ends with no events.
        await Assert.That((await ParseAsync(new byte[] { 0xEF, 0xBB }, useAsync, chunk)).Items).IsEqualTo("");
    }

    [Test]
    [Arguments(false, 7)]
    [Arguments(false, 65536)]
    [Arguments(true, 7)]
    [Arguments(true, 65536)]
    public async Task LongLinesAndDataGrowTheBuffers(bool useAsync, int chunk)
    {
        var longLine = new string('x', 5000);
        var part = new string('y', 700);
        var text = "data: " + longLine + "\n\n" + "data: " + part + "\ndata: " + part + "\ndata: " + part + "\n\n";
        var parser = SseParser.Create(new ChunkedStream(Encoding.UTF8.GetBytes(text), chunk));
        var lengths = new List<string>();
        var values = new List<string>();
        await foreach (var item in Items(parser, useAsync))
        {
            lengths.Add(item.Data.Length.ToString(CultureInfo.InvariantCulture));
            values.Add(item.Data);
        }

        await Assert.That(string.Join(",", lengths)).IsEqualTo("5000,2102");
        await Assert.That(values[0]).IsEqualTo(longLine);
        await Assert.That(values[1]).IsEqualTo(part + "\n" + part + "\n" + part);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ItemParserSeesTypeAndBytes(bool useAsync)
    {
        var seen = new List<string>();
        var parser = SseParser.Create(
            new ChunkedStream(Encoding.UTF8.GetBytes("data: 12\n\nevent: n\ndata: 3\ndata: 4\n\n"), 3),
            (eventType, data) =>
            {
                seen.Add(eventType + ":" + Encoding.UTF8.GetString(data));
                return int.Parse(Encoding.UTF8.GetString(data).Replace("\n", ""), CultureInfo.InvariantCulture);
            });
        var values = new List<string>();
        await foreach (var item in Items(parser, useAsync))
        {
            values.Add(item.EventType + "=" + item.Data.ToString(CultureInfo.InvariantCulture));
        }

        await Assert.That(string.Join(";", seen)).IsEqualTo("message:12;n:3\n4");
        await Assert.That(string.Join(";", values)).IsEqualTo("message=12;n=34");
    }

    [Test]
    public async Task ParserEnumeratesOnlyOnce()
    {
        var parser = SseParser.Create(new MemoryStream(Encoding.UTF8.GetBytes("data: a\n\n")));
        await Assert.That(parser.LastEventId).IsEqualTo("");
        await Assert.That(parser.ReconnectionInterval).IsEqualTo(Timeout.InfiniteTimeSpan);

        // Enumerate defers its check to the first MoveNext, as an iterator does.
        var first = parser.Enumerate();
        var count = 0;
        foreach (var item in first)
        {
            count++;
        }
        await Assert.That(count).IsEqualTo(1);

        var again = Catch<InvalidOperationException>(() => parser.Enumerate().GetEnumerator().MoveNext());
        await Assert.That(again).IsNotNull();

        var againAsync = await CatchAsync<InvalidOperationException>(
            async () => await parser.EnumerateAsync().GetAsyncEnumerator().MoveNextAsync());
        await Assert.That(againAsync).IsNotNull();

        var asyncFirst = SseParser.Create(new MemoryStream(Encoding.UTF8.GetBytes("data: a\n\n")));
        await using (var enumerator = asyncFirst.EnumerateAsync().GetAsyncEnumerator())
        {
            await Assert.That(await enumerator.MoveNextAsync()).IsTrue();
        }
        await Assert.That(Catch<InvalidOperationException>(() => asyncFirst.Enumerate().GetEnumerator().MoveNext()))
            .IsNotNull();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task StoppingEarlyLeavesTheRestUnread(bool useAsync)
    {
        var stream = new ChunkedStream(Encoding.UTF8.GetBytes("data: a\n\ndata: b\n\ndata: c\n\n"), 9);
        var parser = SseParser.Create(stream);
        string? first = null;
        await foreach (var item in Items(parser, useAsync))
        {
            first = item.Data;
            break;
        }

        await Assert.That(first).IsEqualTo("a");
        await Assert.That(stream.Position).IsEqualTo(9L);
    }

    [Test]
    public async Task CreateRejectsNullArguments()
    {
        var stream = Catch<ArgumentNullException>(() => SseParser.Create(null!));
        await Assert.That(stream?.ParamName).IsEqualTo("sseStream");

        var streamOfT = Catch<ArgumentNullException>(() => SseParser.Create<int>(null!, (_, _) => 0));
        await Assert.That(streamOfT?.ParamName).IsEqualTo("sseStream");

        var parser = Catch<ArgumentNullException>(() => SseParser.Create<int>(new MemoryStream(), null!));
        await Assert.That(parser?.ParamName).IsEqualTo("itemParser");
    }

    [Test]
    public async Task CanceledEnumerationThrows()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var parser = SseParser.Create(new ChunkedStream(Encoding.UTF8.GetBytes("data: a\n\n"), 4096));

        var canceled = await CatchAsync<OperationCanceledException>(async () =>
        {
            await foreach (var item in parser.EnumerateAsync(cancellation.Token))
            {
            }
        });

        await Assert.That(canceled).IsNotNull();
    }

    [Test]
    public async Task ParserReadsAnHttpStyleResponseStream()
    {
        // Events written in small reads, as a server flushes them, with a keep-alive comment between them. A retry
        // field in a block with no data still sets the reconnection interval of the next event, as an event type does.
        var stream = new ChunkedStream(
            Encoding.UTF8.GetBytes("retry: 3000\n\n:keep-alive\n\nevent: tick\nid: 1\ndata: {\"n\":1}\n\nevent: tick\nid: 2\ndata: {\"n\":2}\n\n"),
            16);
        var parser = SseParser.Create(stream);
        var items = new List<string>();
        await foreach (var item in parser.EnumerateAsync())
        {
            items.Add(Describe(item));
        }

        await Assert.That(string.Join(" ; ", items)).IsEqualTo("tick|{\"n\":1}|1|30000000 ; tick|{\"n\":2}|2|-");
        await Assert.That(parser.LastEventId).IsEqualTo("2");
        await Assert.That(parser.ReconnectionInterval).IsEqualTo(TimeSpan.FromSeconds(3));
    }

    internal static Task<Parsed> ParseAsync(string text, bool useAsync, int chunk) =>
        ParseAsync(Encoding.UTF8.GetBytes(text), useAsync, chunk);

    internal static async Task<Parsed> ParseAsync(byte[] bytes, bool useAsync, int chunk)
    {
        var parser = SseParser.Create(new ChunkedStream(bytes, chunk));
        var items = new List<string>();
        await foreach (var item in Items(parser, useAsync))
        {
            items.Add(Describe(item));
        }

        return new Parsed(string.Join(" ; ", items), parser.LastEventId, parser.ReconnectionInterval);
    }

    // The parser's items, from EnumerateAsync or from Enumerate.
    internal static async IAsyncEnumerable<SseItem<T>> Items<T>(SseParser<T> parser, bool useAsync)
    {
        if (useAsync)
        {
            await foreach (var item in parser.EnumerateAsync())
            {
                yield return item;
            }
        }
        else
        {
            foreach (var item in parser.Enumerate())
            {
                yield return item;
            }
        }
    }

    // type|data|id|retry ticks, with "-" for an id or retry the item does not carry and \n written out.
    internal static string Describe(SseItem<string> item) =>
        item.EventType + "|" + item.Data.Replace("\n", "\\n") + "|" + (item.EventId ?? "-") + "|" +
        (item.ReconnectionInterval is { } retry ? retry.Ticks.ToString(CultureInfo.InvariantCulture) : "-");

    internal static TException? Catch<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }
        return null;
    }

    internal static async Task<TException?> CatchAsync<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException exception)
        {
            return exception;
        }
        return null;
    }

    internal sealed record Parsed(string Items, string LastEventId, TimeSpan ReconnectionInterval);

    // A read-only stream that hands out at most Chunk bytes per read, synchronously or asynchronously.
    internal sealed class ChunkedStream(byte[] bytes, int chunk) : Stream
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
            var count = Math.Min(Math.Min(chunk, buffer.Length), bytes.Length - _position);
            bytes.AsSpan(_position, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            return Read(buffer.Span);
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
