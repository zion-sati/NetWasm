// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Edits;

/// <summary>Takes one edit after the other. A file that is saved during one makes both a single edit.</summary>
internal sealed class EditLoop(IEditRunner runner, IEditReporter reporter, IEditChecker checker, TimeProvider clock) : IEditLoop
{
    private readonly IEditRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IEditReporter _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
    private readonly IEditChecker _checker = checker ?? throw new ArgumentNullException(nameof(checker));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public async Task<Exception?> RunAsync(SessionState state, ChannelReader<FileSaved> saves)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(saves);
        var isUnchecked = false;
        var (heard, answered) = (0, 0);
        try
        {
            // Files can have been saved since the build read them, so the first look needs no word.
            do
            {
                // Told before this look, so it sees them.
                while (saves.TryRead(out var save))
                {
                    heard++;
                    if (save.HasOtherFiles) state = state with { HasOtherFiles = true };
                }
                EditResult? result = null;
                if (!await TryAsync(async stop => result = await _runner.RunAsync(state, stop).ConfigureAwait(false), saves).ConfigureAwait(false)) continue;
                // The page may have the edit, whatever happens to the report. That is no part of the work which a save stops.
                state = result!.State;
                isUnchecked |= result.Outcome == EditOutcome.Placed;
                // Whoever told of a save waits for an answer, also where the text is the same. The other looks are the loop's own.
                if (heard > answered || result.Outcome != EditOutcome.Nothing) await _reporter.ReportAsync(result, heard).ConfigureAwait(false);
                answered = heard;
                // The page has the edit by now, and the next one matters more. That one is checked with it then.
                if (isUnchecked && await TryAsync(stop => CheckAsync(state, stop), saves).ConfigureAwait(false)) isUnchecked = false;
            }
            while (await WaitAsync(state, saves).ConfigureAwait(false));
            return null;
        }
        catch (Exception failure)
        {
            // Whatever it is, a normal build is right.
            return failure;
        }
    }

    // On a thread of its own, which comes last where the system knows such a thing.
    private Task CheckAsync(SessionState state, CancellationToken stop) => Task.Factory.StartNew(() =>
    {
        Thread.CurrentThread.Priority = ThreadPriority.Lowest;
        _checker.Check(state, stop);
    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    // False if a file was saved meanwhile and stopped it. That is still to be read from the channel.
    private static async Task<bool> TryAsync(Func<CancellationToken, Task> work, ChannelReader<FileSaved> saves)
    {
        using var stop = new CancellationTokenSource();
        var running = Task.Run(() => work(stop.Token), CancellationToken.None);
        await Task.WhenAny(running, saves.WaitToReadAsync(stop.Token).AsTask()).ConfigureAwait(false);
        var isStopped = !running.IsCompleted;
        await stop.CancelAsync().ConfigureAwait(false);
        try
        {
            await running.ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (isStopped)
        {
            return false;
        }
    }

    // False if no word comes any more.
    private async Task<bool> WaitAsync(SessionState state, ChannelReader<FileSaved> saves)
    {
        using var stop = new CancellationTokenSource();
        var save = saves.WaitToReadAsync(stop.Token).AsTask();
        // Such a file can be saved again without a sign of it.
        var isYoung = state.Sources.States.Values.Any(static source => source.IsYoung);
        if (isYoung && await Task.WhenAny(save, Task.Delay(SourceRefresher.Young, _clock, stop.Token)).ConfigureAwait(false) != save)
        {
            await stop.CancelAsync().ConfigureAwait(false);
            return true;
        }
        return await save.ConfigureAwait(false);
    }
}
