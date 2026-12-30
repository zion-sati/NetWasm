// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Threading.Channels;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Compilation;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;
using NetWasm.FastEdits.HandOvers;

namespace NetWasm.FastEdits.Tests.Edits;

public sealed class EditLoopTests : IEditRunner, IEditReporter, IEditChecker
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Channel<FileSaved> _saves = Channel.CreateUnbounded<FileSaved>();
    private readonly Channel<Run> _runs = Channel.CreateUnbounded<Run>();
    private readonly Channel<EditOutcome> _reported = Channel.CreateUnbounded<EditOutcome>();
    private readonly ConcurrentQueue<SessionState> _checked = [];
    private Action<CancellationToken> _whileChecking = static _ => { };
    private Exception? _cannotReport;
    private readonly SessionState _state = State(isYoung: false);
    private readonly Clock _clock = new();
    private readonly List<int> _heard = [];
    private readonly Task<Exception?> _loop;

    public EditLoopTests() => _loop = new EditLoop(this, this, this, _clock).RunAsync(_state, _saves.Reader);

    async Task<EditResult> IEditRunner.RunAsync(SessionState state, CancellationToken cancellationToken)
    {
        var run = new Run(state, cancellationToken);
        await _runs.Writer.WriteAsync(run, CancellationToken.None);
        return await run.End.Task;
    }

    Task IEditReporter.ReportAsync(EditResult result, int saves)
    {
        _heard.Add(saves);
        return _cannotReport is { } failure ? Task.FromException(failure) : _reported.Writer.WriteAsync(result.Outcome).AsTask();
    }

    void IEditChecker.Check(SessionState state, CancellationToken cancellationToken)
    {
        _whileChecking(cancellationToken);
        _checked.Enqueue(state);
    }

    [Fact]
    public async Task ChecksAnEditOnceThePageHasIt()
    {
        var placed = State(isYoung: false);
        (await Next()).Ends(placed, EditOutcome.Placed);
        await Reported();
        Save();
        // The page did not change since.
        (await Next()).Ends(State(isYoung: false), EditOutcome.Held);
        await Reported();
        await Finish();

        Assert.Same(placed, Assert.Single(_checked));
    }

    // The files are the same as before the save that stopped it, so there is no other edit that it could wait for.
    [Fact]
    public async Task ASaveStopsTheCheckWhichIsMadeUpFor()
    {
        var started = new TaskCompletionSource();
        _whileChecking = stop =>
        {
            started.TrySetResult();
            Assert.True(stop.WaitHandle.WaitOne(Limit));
            _whileChecking = static _ => { };
            stop.ThrowIfCancellationRequested();
        };
        (await Next()).Ends(_state, EditOutcome.Placed);
        await started.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
        Assert.Equal(EditOutcome.Placed, await Reported());

        Save();
        var next = await Next();
        Assert.Empty(_checked);
        next.Ends(_state, EditOutcome.Nothing);
        Assert.Equal(EditOutcome.Nothing, await Reported());
        await Finish();

        Assert.Single(_checked);
    }

    [Fact]
    public async Task AWrongEditEndsTheEdits()
    {
        var failure = new NoFastEditsException("a reason");
        _whileChecking = _ => throw failure;

        (await Next()).Ends(_state, EditOutcome.Placed);

        Assert.Same(failure, await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LooksAtOnceAndAfterEachSave()
    {
        var first = await Next();
        Assert.Same(_state, first.State);
        var second = State(isYoung: false);
        first.Ends(second, EditOutcome.Placed);
        Assert.Equal(EditOutcome.Placed, await Reported());

        Save();
        var next = await Next();
        Assert.Same(second, next.State);
        next.Ends(second, EditOutcome.Nothing);
        // Or whoever told of the save would take the process for one that hangs.
        Assert.Equal(EditOutcome.Nothing, await Reported());
        Save();
        (await Next()).Ends(second, EditOutcome.Held);
        Assert.Equal(EditOutcome.Held, await Reported());
        await Finish();
        // Of how many saves it had heard each time.
        Assert.Equal([0, 1, 2], _heard);
        // Between two saves it sleeps.
        Assert.Empty(_clock.Waits);
    }

    // Until an edit has taken it, whatever stops the one that began to.
    [Fact]
    public async Task ANewFileIsAskedForOnce()
    {
        var first = await Next();
        Assert.False(first.State.HasOtherFiles);
        Save(isOther: true);
        await first.Stopped();
        first.End.SetCanceled(first.Stop);
        var second = await Next();
        Assert.True(second.State.HasOtherFiles);
        Save();
        await second.Stopped();
        second.End.SetCanceled(second.Stop);
        var third = await Next();
        Assert.True(third.State.HasOtherFiles);
        third.Ends(third.State with { HasOtherFiles = false }, EditOutcome.Placed);
        Assert.Equal(EditOutcome.Placed, await Reported());
        Save();

        var last = await Next();

        Assert.False(last.State.HasOtherFiles);
        last.Ends(_state, EditOutcome.Nothing);
        await Reported();
        await Finish();
        Assert.Equal([2, 3], _heard);
    }

    // As a change of the branch brings them. Those that are heard of while the first one stops are looked at together.
    [Fact]
    public async Task TwentyFilesAtOnceAreLookedAtOnce()
    {
        var first = await Next();
        for (var file = 0; file < 20; file++) Save(isOther: file % 2 == 0);
        await first.Stopped();
        first.End.SetCanceled(first.Stop);

        var next = await Next();

        Assert.True(next.State.HasOtherFiles);
        next.Ends(_state, EditOutcome.Placed);
        Assert.Equal(EditOutcome.Placed, await Reported());
        await Finish();
        Assert.Equal([20], _heard);
    }

    // The page keeps its state, so the next look has both edits.
    [Fact]
    public async Task ASaveStopsTheEditAndStartsAgain()
    {
        var first = await Next();
        Save();
        await first.Stopped();
        first.End.SetCanceled(first.Stop);

        var next = await Next();

        Assert.Same(_state, next.State);
        next.Ends(_state, EditOutcome.Placed);
        Assert.Equal(EditOutcome.Placed, await Reported());
        await Finish();
        Assert.Equal([1], _heard);
    }

    [Fact]
    public async Task AnEditThatWasPlacedAllTheSameCounts()
    {
        var first = await Next();
        Save();
        await first.Stopped();
        var placed = State(isYoung: false);
        first.Ends(placed, EditOutcome.Placed);

        Assert.Equal(EditOutcome.Placed, await Reported());
        var next = await Next();
        Assert.Same(placed, next.State);
        next.Ends(placed, EditOutcome.Nothing);
        Assert.Equal(EditOutcome.Nothing, await Reported());
        await Finish();
    }

    // The page has the edit then. The loop must not go on from before it, as after an edit that the save stopped.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AReportThatFailsEndsTheEdits(bool isStopped)
    {
        _cannotReport = new OperationCanceledException("The pipe is closed.");
        var first = await Next();
        if (isStopped)
        {
            Save();
            await first.Stopped();
        }
        first.Ends(State(isYoung: false), EditOutcome.Placed);

        Assert.Same(_cannotReport, await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
        Assert.False(_runs.Reader.TryRead(out _));
    }

    // Or the user would read of an edit that nobody made.
    [Fact]
    public async Task OnlyTheLookAfterASaveAnswersIt()
    {
        (await Next()).Ends(_state, EditOutcome.Nothing);
        Save();
        (await Next()).Ends(State(isYoung: true), EditOutcome.Nothing);
        Assert.Equal(EditOutcome.Nothing, await Reported());

        (await Next()).Ends(_state, EditOutcome.Nothing);

        await Finish();
        Assert.False(_reported.Reader.TryRead(out _));
    }

    [Fact]
    public async Task AFileThatWasJustWrittenIsLookedAtOnceMore()
    {
        (await Next()).Ends(State(isYoung: true), EditOutcome.Nothing);
        (await Next()).Ends(_state, EditOutcome.Nothing);

        await Finish();
        Assert.Equal([SourceRefresher.Young], _clock.Waits);
    }

    [Fact]
    public async Task ASaveDoesNotWaitForAYoungFile()
    {
        _clock.Stands = true;
        (await Next()).Ends(State(isYoung: true), EditOutcome.Nothing);
        Save();

        (await Next()).Ends(_state, EditOutcome.Nothing);

        Assert.Equal(EditOutcome.Nothing, await Reported());
        await Finish();
    }

    [Fact]
    public async Task WithoutAnyoneToTellItStopsTheEdit()
    {
        var first = await Next();
        _saves.Writer.Complete();
        await first.Stopped();
        first.End.SetCanceled(first.Stop);

        Assert.Null(await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    // Also one that names no reason, such as a file that is locked for a moment.
    [Theory]
    [InlineData(typeof(BuildNeededException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(OperationCanceledException))]
    [InlineData(typeof(KeyNotFoundException))]
    [InlineData(typeof(OutOfMemoryException))]
    public async Task WhateverGoesWrongIsLeftToABuild(Type kind)
    {
        var failure = kind == typeof(BuildNeededException) ? new BuildNeededException("a reason") : (Exception)Activator.CreateInstance(kind)!;
        (await Next()).End.SetException(failure);

        Assert.Same(failure, await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AFailureOfAStoppedEditCountsToo()
    {
        var first = await Next();
        Save();
        await first.Stopped();
        var failure = new IOException();
        first.End.SetException(failure);

        Assert.Same(failure, await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NeedsAllItIsGiven()
    {
        var loop = new EditLoop(this, this, this, _clock);

        await Assert.ThrowsAsync<ArgumentNullException>("state", () => loop.RunAsync(null!, _saves.Reader));
        await Assert.ThrowsAsync<ArgumentNullException>("saves", () => loop.RunAsync(_state, null!));
    }

    private static SessionState State(bool isYoung) => new(
        new("", ImmutableDictionary<string, FileState>.Empty, "App", new("", [], "", ImmutableDictionary<string, string>.Empty), new("", "", "", "", "", null, null, "", "", "")),
        ImmutableDictionary<string, FileState>.Empty, null!, null!, null, new(new(null!, "", null!, null!, null!, [], null!, null!), ImmutableDictionary<string, SourceState>.Empty.Add("a.cs", new(default, isYoung))), new([], [], []));

    private void Save(bool isOther = false) => Assert.True(_saves.Writer.TryWrite(new(isOther)));

    private async Task<Run> Next() => await _runs.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit);

    private async Task<EditOutcome> Reported() => await _reported.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(Limit);

    private async Task Finish()
    {
        _saves.Writer.Complete();
        Assert.Null(await _loop.WaitAsync(Limit, TestContext.Current.CancellationToken));
        Assert.False(_reported.Reader.TryRead(out _));
        Assert.False(_runs.Reader.TryRead(out _));
    }

    // Each wait is over at once, or never.
    private sealed class Clock : TimeProvider
    {
        public ConcurrentQueue<TimeSpan> Waits { get; } = [];
        public bool Stands { get; set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Enqueue(dueTime);
            return base.CreateTimer(callback, state, Stands ? Timeout.InfiniteTimeSpan : TimeSpan.Zero, period);
        }
    }

    private sealed record Run(SessionState State, CancellationToken Stop)
    {
        public TaskCompletionSource<EditResult> End { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Ends(SessionState state, EditOutcome outcome) => End.SetResult(new(state, outcome, []));

        public async Task Stopped()
        {
            var stopped = new TaskCompletionSource();
            using var registration = Stop.Register(stopped.SetResult);
            await stopped.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
        }
    }
}
