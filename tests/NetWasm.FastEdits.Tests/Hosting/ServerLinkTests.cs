// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO.Pipelines;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using NetWasm.FastEdits.Hosting;

namespace NetWasm.FastEdits.Tests.Hosting;

/// <summary>What goes over the standard input and output of the process.</summary>
public sealed class ServerLinkTests
{
    private static async Task<(List<ServerMessage> Messages, Exception? Failure)> Read(params string[] parts)
    {
        var pipe = new Pipe();
        var messages = Channel.CreateUnbounded<ServerMessage>();
        var reading = new ServerReader(pipe.Reader.AsStream()).ReadAsync(messages.Writer);
        foreach (var part in parts)
        {
            await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(part), TestContext.Current.CancellationToken);
            await Task.Yield();
        }
        await pipe.Writer.CompleteAsync();
        await reading;
        var heard = new List<ServerMessage>();
        while (messages.Reader.TryRead(out var message)) heard.Add(message);
        return (heard, await Record.ExceptionAsync(() => messages.Reader.Completion));
    }

    [Theory]
    [InlineData("load\nchanged\nchanged\n")]
    [InlineData("lo", "ad\nchan", "ged\nchanged", "\n")]
    // The server was ended in the middle of a word.
    [InlineData("load\nchanged\nchanged\nlo")]
    public async Task HearsEachLineUntilTheServerEnds(params string[] parts)
    {
        var (messages, failure) = await Read(parts);

        Assert.Equal([ServerMessage.Load, ServerMessage.Changed, ServerMessage.Changed], messages);
        Assert.Null(failure);
    }

    [Fact]
    public async Task HearsOfANewFile() => Assert.Equal([ServerMessage.Files, ServerMessage.Changed], (await Read("files\nchanged\n")).Messages);

    // More of them than there is room for at once.
    [Fact]
    public async Task HearsManyAtOnce()
    {
        var (messages, failure) = await Read(string.Concat(Enumerable.Repeat("changed\n", 1000)));

        Assert.Equal(1000, messages.Count);
        Assert.Null(failure);
    }

    [Theory]
    [InlineData("Load\n")]
    [InlineData("\n")]
    [InlineData("load \n")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123")]
    public async Task WhatItDoesNotKnowEndsTheProcess(string text)
    {
        var (messages, failure) = await Read("load\n", text);

        Assert.Equal([ServerMessage.Load], messages);
        Assert.IsType<InvalidDataException>(failure);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(NotSupportedException))]
    public async Task ABrokenInputEndsTheProcess(Type kind)
    {
        var pipe = new Pipe();
        await pipe.Writer.CompleteAsync((Exception)Activator.CreateInstance(kind)!);
        var messages = Channel.CreateUnbounded<ServerMessage>();

        await new ServerReader(pipe.Reader.AsStream()).ReadAsync(messages.Writer);

        Assert.IsType(kind, await Record.ExceptionAsync(() => messages.Reader.Completion));
    }

    private static async Task<JsonElement> Write(params string[] lines)
    {
        using var output = new MemoryStream();
        await new ServerWriter(output).WriteAsync(new(AnswerKind.Build, NeedsBuild: true, [.. lines]));
        var text = Encoding.UTF8.GetString(output.ToArray());
        Assert.InRange(output.Length, 1, ServerWriter.Longest);
        Assert.Equal(text.Length - 1, text.IndexOf('\n', StringComparison.Ordinal));
        return JsonElement.Parse(text);
    }

    private static string[] Lines(JsonElement answer) => [.. answer.GetProperty("lines").EnumerateArray().Select(static line => line.GetString()!)];

    [Fact]
    public async Task AnAnswerIsOneLine()
    {
        var answer = await Write("one\ntwo", "three");

        Assert.Equal("Build", answer.GetProperty("kind").GetString());
        Assert.True(answer.GetProperty("needsBuild").GetBoolean());
        Assert.Equal(["one\ntwo", "three"], Lines(answer));
    }

    [Fact]
    public async Task ALongLineIsCut()
    {
        var line = new string('a', ServerWriter.LongestLine);

        Assert.Equal([line, line + "..."], Lines(await Write(line, line + "b")));
    }

    [Theory]
    [InlineData(100, 'a', 3000)]
    // Each takes six bytes.
    [InlineData(8, '\u0001', 4000)]
    public async Task OfManyLinesTheFirstAreShown(int count, char filler, int length)
    {
        var lines = Enumerable.Range(0, count).Select(number => number + new string(filler, length)).ToArray();

        var shown = Lines(await Write(lines));

        Assert.InRange(shown.Length, 2, count);
        Assert.Equal(lines[..(shown.Length - 1)], shown[..^1]);
        Assert.Equal($"... and {count - shown.Length + 1} more", shown[^1]);
    }

    [Fact]
    public async Task NeedsItsInputs()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("messages", static () => new ServerReader(Stream.Null).ReadAsync(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("answer", static () => new ServerWriter(Stream.Null).WriteAsync(null!));
    }
}
