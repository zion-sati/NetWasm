// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

/// <summary>
/// Starts the edits anew after each build. However they end, but for the server's own word, the server hears that a build is needed:
/// there is no failure that leaves the page without a saved file and nobody who knows.
/// </summary>
internal sealed class SessionHost(ISessionNoteReader notes, ISessionOpener opener, IEditLoop edits, IServerWriter server, TextWriter log) : ISessionHost
{
    private readonly ISessionNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    private readonly ISessionOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IEditLoop _edits = edits ?? throw new ArgumentNullException(nameof(edits));
    private readonly IServerWriter _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly TextWriter _log = log ?? throw new ArgumentNullException(nameof(log));

    public async Task RunAsync(ChannelReader<ServerMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var saves = Channel.CreateUnbounded<FileSaved>();
        var stop = new CancellationTokenSource();
        var session = Task.CompletedTask;
        var unheard = new TaskCompletionSource<bool>();
        try
        {
            while (await (await Task.WhenAny(messages.WaitToReadAsync().AsTask(), unheard.Task).ConfigureAwait(false)).ConfigureAwait(false))
            {
                messages.TryRead(out var message);
                if (message is ServerMessage.Changed or ServerMessage.Files)
                {
                    saves.Writer.TryWrite(new(message == ServerMessage.Files));
                    continue;
                }
                await EndAsync().ConfigureAwait(false);
                stop.Dispose();
                (saves, stop) = (Channel.CreateUnbounded<FileSaved>(), new());
                await _server.WriteAsync(new(AnswerKind.Loading, NeedsBuild: false, [])).ConfigureAwait(false);
                var (reader, token) = (saves.Reader, stop.Token);
                session = Task.Run(() => TryAsync(reader, token), CancellationToken.None);
            }
        }
        finally
        {
            await EndAsync().ConfigureAwait(false);
            stop.Dispose();
        }

        async Task EndAsync()
        {
            // Before the edits end: what they fail with then is about the build before, and the server wants no answer.
            await stop.CancelAsync().ConfigureAwait(false);
            saves.Writer.TryComplete();
            await session.ConfigureAwait(false);
        }

        // A server that cannot be told learns it from the end of this process.
        async Task TryAsync(ChannelReader<FileSaved> reader, CancellationToken token)
        {
            try
            {
                await RunAsync(reader, token).ConfigureAwait(false);
            }
            catch (Exception failure)
            {
                unheard.TrySetException(failure);
            }
        }
    }

    private async Task RunAsync(ChannelReader<FileSaved> saves, CancellationToken stop)
    {
        var isOpen = false;
        Exception? failure;
        try
        {
            var state = _opener.Open(_notes.Read(), stop);
            isOpen = true;
            await _server.WriteAsync(new(AnswerKind.Ready, NeedsBuild: false, [])).ConfigureAwait(false);
            failure = await _edits.RunAsync(state, saves).ConfigureAwait(false);
        }
        catch (Exception thrown)
        {
            failure = thrown;
        }
        var isStopped = stop.IsCancellationRequested;
        if (failure is null || isStopped && failure is OperationCanceledException) return;
        if (failure is not (BuildNeededException or NewProcessException or NoFastEditsException)) _log.WriteLine(failure);
        // The server has another build by now and wants no answer.
        if (isStopped) return;
        await _server.WriteAsync(failure switch
        {
            BuildNeededException => new(AnswerKind.Build, NeedsBuild: true, [failure.Message]),
            NewProcessException => new(AnswerKind.Restart, NeedsBuild: false, [failure.Message]),
            // Before the first edit the page has what the build made, unless a file was saved since.
            NoFastEditsException => new(AnswerKind.Off, NeedsBuild: isOpen || saves.TryPeek(out _), [failure.Message]),
            _ => new(AnswerKind.Failed, NeedsBuild: true, [$"{failure.GetType()}: {failure.Message}"]),
        }).ConfigureAwait(false);
    }
}
