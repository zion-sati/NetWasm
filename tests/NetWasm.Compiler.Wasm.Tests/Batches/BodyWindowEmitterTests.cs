// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class BodyWindowEmitterTests
{
    [Theory]
    [InlineData(1, 3, false)]
    [InlineData(1, 3, true)]
    [InlineData(2, 1, false)]
    [InlineData(2, 1, true)]
    [InlineData(2, 5, false)]
    [InlineData(2, 5, true)]
    [InlineData(4, 2, true)]
    public void EachBodyIsEmittedOnceByTheWorkerThatOwnsIt(int workerCount, int count, bool isBeside)
    {
        var workers = Enumerable.Range(0, workerCount).Select(static _ => BatchFixtures.Worker()).ToArray();
        var window = new EmittedWindow(10, count);
        var emitters = new ManagedBodyWorker?[count];
        var bodies = Enumerable.Range(0, count).Select(static _ => BatchFixtures.Emission([0x0B])).ToArray();
        var alongside = 0;

        new BodyWindowEmitter(workers, LargeStackWorkRunnerFactory.Shared).Emit(window, (worker, index) =>
        {
            Assert.Null(Interlocked.Exchange(ref emitters[index - 10], worker));
            return bodies[index - 10];
        }, isBeside ? () => Interlocked.Increment(ref alongside) : null);

        Assert.Equal(bodies, window.Results);
        Assert.Equal(emitters, window.Owners);
        Assert.All(window.Owners, owner => Assert.Contains(owner, workers));
        Assert.All(window.Failures, Assert.Null);
        Assert.Equal(isBeside ? 1 : 0, alongside);
    }

    // Hosts without threads have one worker.
    [Fact]
    public void OneWorkerWorksOnTheCallingThreadAfterTheWorkAlongside()
    {
        var caller = Environment.CurrentManagedThreadId;
        var events = new List<string>();

        new BodyWindowEmitter([BatchFixtures.Worker()], LargeStackWorkRunnerFactory.Shared).Emit(new EmittedWindow(0, 2), (_, index) =>
        {
            Assert.Equal(caller, Environment.CurrentManagedThreadId);
            events.Add($"emit {index}");
            return null!;
        }, () => events.Add("alongside"));

        Assert.Equal(["alongside", "emit 0", "emit 1"], events);
    }

    // A failing body does not stop the others, and its worker's log is ended for the next.
    [Fact]
    public void ABodysFailureIsKeptWithItsIndex()
    {
        var window = new EmittedWindow(0, 3);

        new BodyWindowEmitter([BatchFixtures.Worker()], LargeStackWorkRunnerFactory.Shared).Emit(window, (_, index) =>
            index == 1 ? throw new InvalidOperationException("body 1") : BatchFixtures.Emission([0x0B]), alongside: null);

        Assert.Equal("body 1", window.Failures[1]!.SourceException.Message);
        Assert.Null(window.Failures[0]);
        Assert.Null(window.Failures[2]);
        Assert.NotNull(window.Results[2]);
    }

    [Fact]
    public void AFailureOfTheWorkAlongsideIsThrown()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new BodyWindowEmitter([BatchFixtures.Worker(), BatchFixtures.Worker()], LargeStackWorkRunnerFactory.Shared).Emit(new EmittedWindow(0, 4),
                static (_, _) => null!, static () => throw new InvalidOperationException("alongside")));

        Assert.Equal("alongside", failure.Message);
    }

    [Fact]
    public void AWindowAndItsEmissionAreRequired()
    {
        var emitter = new BodyWindowEmitter([], LargeStackWorkRunnerFactory.Shared);

        Assert.Throws<ArgumentNullException>("window", () => emitter.Emit(null!, null!, null));
        Assert.Throws<ArgumentNullException>("emit", () => emitter.Emit(new EmittedWindow(0, 1), null!, null));
    }
}
