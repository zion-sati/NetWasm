// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class LoadedCompilerCaller(IPipeConnector pipes, IMessageReader reader, IMessageWriter writer, IEditVerdict verdict, TimeProvider clock) : ILoadedCompilerCaller
{
    private readonly IPipeConnector _pipes = pipes ?? throw new ArgumentNullException(nameof(pipes));
    private readonly IMessageReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IMessageWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IEditVerdict _verdict = verdict ?? throw new ArgumentNullException(nameof(verdict));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public LoadedCompilerAnswer? Call(LoadedCompilerNote compiler, LoadedCompilerRequest request, TimeSpan accepts, TimeSpan answers)
    {
        ArgumentNullException.ThrowIfNull(compiler);
        ArgumentNullException.ThrowIfNull(request);
        var start = _clock.GetTimestamp();
        using var stream = _pipes.Connect(compiler.Name, accepts);
        if (stream is null || !Write(stream, request, Left()))
            return null;
        // It may still write the files of the build before.
        if (Read(stream, Left()) is not { Kind: LoadedCompilerAnswerKind.Accepted } accepted) return null;
        var answer = Read(stream, answers) ?? accepted;
        if (answer.Kind != LoadedCompilerAnswerKind.Compiled) return answer;
        var keeps = _verdict.Keeps(answer);
        var isTold = Write(stream, new(LoadedCompilerRequest.CurrentProtocol, keeps ? LoadedCompilerRequestKind.Keep : LoadedCompilerRequestKind.Drop), answers);
        return keeps && isTold ? answer : answer with { Kind = LoadedCompilerAnswerKind.Dropped };

        TimeSpan Left() => accepts - _clock.GetElapsedTime(start) is { Ticks: > 0 } left ? left : TimeSpan.Zero;
    }

    private bool Write(Stream stream, LoadedCompilerRequest request, TimeSpan limit) =>
        _writer.Write(stream, JsonSerializer.SerializeToUtf8Bytes(request, LoadedCompilerJsonContext.Default.LoadedCompilerRequest), limit);

    private LoadedCompilerAnswer? Read(Stream stream, TimeSpan limit)
    {
        if (_reader.Read(stream, LoadedCompilerAnswer.Longest, limit) is not { } message) return null;
        try
        {
            return JsonSerializer.Deserialize(message, LoadedCompilerJsonContext.Default.LoadedCompilerAnswer);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
